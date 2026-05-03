using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.SavePlaylists;

public sealed record SavePlaylistsCommand(
    IReadOnlyList<string> PlaylistNames,
    string Platform) : IRequest<Result>;
