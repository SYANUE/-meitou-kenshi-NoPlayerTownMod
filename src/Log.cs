namespace NoPlayerTown;

/// <summary>
/// The mod's log, so the patches (called on any thread) can write to the game's log without carrying a context around.
/// </summary>
public static class Log
{
    /// <summary>
    /// Writes one line to the game log; set once in <see cref="ModEntry.Initialize"/>.
    /// </summary>
    static Action<string>? s_write;

    /// <summary>
    /// Points the mod's log at the game's, prefixed with the mod id by the game.
    /// </summary>
    public static void Init(Action<string> write) => s_write = write;

    /// <summary>
    /// One line in the game's log; nothing before <see cref="Init"/>.
    /// </summary>
    public static void Info(string message) => s_write?.Invoke(message);
}
