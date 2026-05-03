using Application.Common.Abstractions;
using Application.Playlists.Common;
using Domain.Abstractions;
using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.SavePlaylists;

internal sealed class SavePlaylistsCommandHandler : IRequestHandler<SavePlaylistsCommand, Result>
{
    private readonly IPlaylistStrategyResolver _strategyResolver;
    private readonly IPlaylistConfigRepository _configRepository;

    public SavePlaylistsCommandHandler(
        IPlaylistStrategyResolver strategyResolver,
        IPlaylistConfigRepository configRepository)
    {
        _strategyResolver = strategyResolver;
        _configRepository = configRepository;
    }

    public async Task<Result> Handle(SavePlaylistsCommand request, CancellationToken cancellationToken)
    {
        var strategyResult = _strategyResolver.ResolveByPlatform(request.Platform);
        if (strategyResult.IsFailure)
            return Result.Failure(strategyResult.Error);

        var strategy = strategyResult.Value;

        var userPlaylistsResult = await strategy.GetUserPlaylistsAsync(cancellationToken);
        if (userPlaylistsResult.IsFailure)
            return Result.Failure(userPlaylistsResult.Error);

        var userPlaylists = userPlaylistsResult.Value;

        var existingConfigResult = await _configRepository.GetAllAsync(cancellationToken);
        if (existingConfigResult.IsFailure)
            return Result.Failure(existingConfigResult.Error);

        var config = existingConfigResult.Value.ToList();
        var errors = new List<Error>();

        foreach (var name in request.PlaylistNames)
        {
            var matched = userPlaylists.FirstOrDefault(p =>
                string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

            if (matched is null)
            {
                errors.Add(ApplicationError.PlaylistNotFoundByName(name));
                continue;
            }

            var url = strategy.BuildConfigUrl(matched.Id);
            var alreadyExists = config.Any(e =>
                string.Equals(e.Name, matched.Name, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(e.Url, url, StringComparison.Ordinal));

            if (!alreadyExists)
                config.Add(new PlaylistConfigEntry(matched.Name, url));
        }

        var saveResult = await _configRepository.SaveAsync(config, cancellationToken);
        if (saveResult.IsFailure)
            return saveResult;

        return errors.Count == 0
            ? Result.Success()
            : Result.Failure(errors);
    }
}
