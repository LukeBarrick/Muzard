using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.DownloadPlaylist;

public sealed record DownloadPlaylistCommand(string PlaylistUrl, string OutputFolder) : IRequest<Result>;
