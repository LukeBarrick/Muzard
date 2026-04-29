using Domain.Common.Abstractions;
using MediatR;

namespace Application.Playlists.Commands.SyncLibrary;

public sealed record SyncLibraryCommand(
    string BaseDirectory,
    IReadOnlyList<string> PlaylistNames) : IRequest<Result>;
