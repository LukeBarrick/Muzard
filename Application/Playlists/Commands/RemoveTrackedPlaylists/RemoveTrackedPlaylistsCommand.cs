using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.RemoveTrackedPlaylists;

public sealed record RemoveTrackedPlaylistsCommand(IReadOnlyList<string> PlaylistNames) : IRequest<Result>;
