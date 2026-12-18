namespace MoltraxMusic;

internal static class Sources
{
    // Windows reports either the packaged app ID, the executable name, or the full path.
    internal static bool IsSpotify(string? id) =>
        !string.IsNullOrEmpty(id) &&
        (id.Equals("Spotify.exe",StringComparison.OrdinalIgnoreCase)
        || id.Equals("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",StringComparison.OrdinalIgnoreCase)
        || id.EndsWith(@"\Spotify.exe",StringComparison.OrdinalIgnoreCase));
}
