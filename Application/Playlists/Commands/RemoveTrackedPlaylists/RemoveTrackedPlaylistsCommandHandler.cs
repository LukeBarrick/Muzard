using Application.Common.Abstractions;
using Application.Playlists.Common;
using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.RemoveTrackedPlaylists;

internal sealed class RemoveTrackedPlaylistsCommandHandler : IRequestHandler<RemoveTrackedPlaylistsCommand, Result>
{
    private readonly IPlaylistConfigRepository _configRepository;

    public RemoveTrackedPlaylistsCommandHandler(IPlaylistConfigRepository configRepository)
    {
        _configRepository = configRepository;
    }

    public async Task<Result> Handle(RemoveTrackedPlaylistsCommand request, CancellationToken cancellationToken)
    {
        var existingConfigResult = await _configRepository.GetAllAsync(cancellationToken);
        if (existingConfigResult.IsFailure)
            return Result.Failure(existingConfigResult.Error);

        var config = existingConfigResult.Value;
        var errors = new List<Domain.Abstractions.Error>();

        foreach (var name in request.PlaylistNames)
        {
            if (!config.Remove(name))
                errors.Add(ApplicationError.PlaylistNotFoundByName(name));
        }

        var saveResult = await _configRepository.SaveAsync(config, cancellationToken);
        if (saveResult.IsFailure)
            return saveResult;

        return errors.Count == 0
            ? Result.Success()
            : Result.Failure(errors);
    }
}
