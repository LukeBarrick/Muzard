using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.RemoveLocalTracks;

public sealed record RemoveLocalTracksCommand(string playlistUrl, string inputPath) : IRequest<Result>;