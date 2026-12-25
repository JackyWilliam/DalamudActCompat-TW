using DactAccount.Protocol;
using DalamudActCompat.Account;
using DalamudActCompat.Infrastructure.Cloud;

// The Taiwan build reports the player's real client build. That the account program sends it to
// the server on every request is checked with the shipped program in AccountProgramSmokeTests.
internal static class CloudClientIdentitySmokeTests
{
    internal static void Run(string root)
    {
        const string build = "2026.09.14.0000.0000";
        var directory = Path.Combine(root, "client-identity");
        Directory.CreateDirectory(directory);
        var executable = Path.Combine(directory, "ffxiv_dx11.exe");
        var versionFile = Path.Combine(directory, "ffxivgame.ver");
        Check(CloudClientIdentity.ReadRunningGameVersion(executable) is null, "Missing game version was fabricated.");
        File.WriteAllText(versionFile, build + "\n");
        Check(CloudClientIdentity.ReadRunningGameVersion(executable) == build, "Installed game build was not read.");
        Check(CloudClientIdentity.ReadRunningGameVersion(Path.Combine(directory, "test.exe")) is null, "A test host was mistaken for FFXIV.");
        File.WriteAllText(versionFile, "2026.09.14.0000.0000\r\nX-Other: injected");
        Check(CloudClientIdentity.ReadRunningGameVersion(executable) is null, "Malformed version could become an HTTP header.");

        var hello = new AccountHello("1.0.2.4", CloudBackupRegions.Taiwan, build, "config", "rollback").ToRequest();
        Check(hello is { Operation: AccountProtocol.Hello, GameRegion: "TW", GameVersion: build, PluginVersion: "1.0.2.4" } &&
              CloudBackupRegions.Normalize(CloudBackupRegions.Taiwan) == "TW",
            "The Taiwan region or the game version was not handed to the account program.");
        Console.WriteLine("Cloud client identity: actual game-version file, unknown/malformed input and TW handshake passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
