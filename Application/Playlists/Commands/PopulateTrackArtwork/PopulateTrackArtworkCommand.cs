using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.PopulateTrackArtwork;

/// <param name="Platform">Platform name, e.g. "Spotify" or "SoundCloud".</param>
/// <param name="TrackId">Spotify track id or SoundCloud track URN.</param>
/// <param name="FilePath">Path of the local MP3 to populate.</param>
public sealed record PopulateTrackArtworkCommand(
    string Platform,
    string TrackId,
    string FilePath) : IRequest<Result>;
