using System.Text.Json;

namespace Genealogie.Cli.Sessions;

/// <summary>
/// Keeps one session per API address in a file readable by its owner only, so that each command does not ask for a
/// login code and a production session is never sent to a test environment.
/// </summary>
public sealed class SessionStore(string filePath)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public string FilePath { get; } = filePath;

    /// <summary>
    /// The store in the application data of the user: <c>~/.config/genealogie/sessions.json</c> on Linux,
    /// <c>~/Library/Application Support/genealogie/sessions.json</c> on macOS, <c>%APPDATA%\genealogie\sessions.json</c> on Windows.
    /// </summary>
    public static SessionStore InUserProfile() =>
        new(Environment.GetEnvironmentVariable("GENEALOGIE_SESSION_FILE")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "genealogie", "sessions.json"));

    public Session? Find(Uri api) => Read().GetValueOrDefault(api.AbsoluteUri);

    public void Save(Uri api, Session session)
    {
        var sessions = Read();
        sessions[api.AbsoluteUri] = session;
        Write(sessions);
    }

    public void Forget(Uri api)
    {
        var sessions = Read();
        if (sessions.Remove(api.AbsoluteUri))
        {
            Write(sessions);
        }
    }

    /// <summary>
    /// Waits until no other command is renewing a session, then keeps them waiting until disposed. A key renews a
    /// session only once, so commands run side by side must renew one after the other.
    /// </summary>
    public async Task<IDisposable> LockRenewal(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        while (true)
        {
            try
            {
                return new FileStream($"{FilePath}.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
            }
        }
    }

    private Dictionary<string, Session> Read() =>
        File.Exists(FilePath)
            ? JsonSerializer.Deserialize<Dictionary<string, Session>>(File.ReadAllText(FilePath), Json) ?? []
            : [];

    // Written aside then moved over the file, so that a command reading it meanwhile never finds it half written.
    private void Write(Dictionary<string, Session> sessions)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var pending = $"{FilePath}.{Environment.ProcessId}.pending";
        File.WriteAllText(pending, JsonSerializer.Serialize(sessions, Json));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(pending, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.Move(pending, FilePath, overwrite: true);
    }
}
