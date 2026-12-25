using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;

// Loads the built plugin the way Dalamud's loader does with PreferSharedTypes off: an assembly the
// plugin's deps.json or folder provides is loaded privately, anything else falls back to the
// default context. On API 13 (.NET 9) the AI SDK used to bring System.Text.Json 10 into the plugin
// while framework assemblies such as System.Net.Http.Json stayed bound to the in-box copy, so a JSON
// type handed across that line named two different types and failed with MissingMethodException.
// The SDK is gone since CN c49998d; the checks stay so a packaged copy cannot split JSON types again.
// One test process shares a single copy, so only this split context reproduces what the game does.
internal static class PluginLoadContextSmokeTests
{
    internal static async Task RunAsync(string pluginDirectory)
    {
        var main = Path.Combine(pluginDirectory, "DalamudActCompat.dll");
        Check(File.Exists(main), $"Plugin build output is missing: {main}");
        Check(!ReferencesAssembly(main, "System.Net.Http.Json"),
            "DalamudActCompat.dll must not call System.Net.Http.Json: its JSON types are not the plugin's own on API 13.");

        var context = new DalamudLikeContext(main);
        try
        {
            var plugin = context.LoadFromAssemblyPath(main);
            if (File.Exists(Path.Combine(pluginDirectory, "System.Text.Json.dll")))
            {
                // The premise of this test: the packaged copy wins inside the plugin, as in Dalamud.
                var json = context.LoadFromAssemblyName(new AssemblyName("System.Text.Json"));
                Check(AssemblyLoadContext.GetLoadContext(json) == context,
                    "The packaged System.Text.Json was not loaded privately; the split this test guards is not reproduced.");
            }

            // Sign-in goes to the account program as JSON over a pipe: write and read one request
            // with the plugin's own copies of the generated serializers.
            const string protocol = "DactAccount.Protocol.";
            var requestType = plugin.GetType(protocol + "AccountRequest", throwOnError: true)!;
            var transport = plugin.GetType(protocol + "AccountProtocol", throwOnError: true)!;
            var generated = plugin.GetType(protocol + "AccountProtocolJson", throwOnError: true)!;
            var typeInfo = generated.GetProperty("AccountRequest")!.GetValue(generated.GetProperty("Default")!.GetValue(null))!;
            var request = Activator.CreateInstance(requestType)!;
            requestType.GetProperty("Username")!.SetValue(request, "fixture");
            requestType.GetProperty("GameVersion")!.SetValue(request, "2026.09.14.0000.0000");
            using var pipe = new MemoryStream();
            await (Task)transport.GetMethod("WriteAsync")!.MakeGenericMethod(requestType)
                .Invoke(null, [pipe, request, typeInfo, 65536, CancellationToken.None])!;
            pipe.Position = 0;
            var reading = (Task)transport.GetMethod("ReadAsync")!.MakeGenericMethod(requestType)
                .Invoke(null, [pipe, typeInfo, 65536, CancellationToken.None])!;
            await reading;
            var received = reading.GetType().GetProperty("Result")!.GetValue(reading)!;
            Check(AssemblyLoadContext.GetLoadContext(requestType.Assembly) == context &&
                  requestType.GetProperty("Username")!.GetValue(received) as string == "fixture" &&
                  requestType.GetProperty("GameVersion")!.GetValue(received) as string == "2026.09.14.0000.0000",
                "Account JSON did not round-trip inside a Dalamud-like plugin context.");

            // AI assistant: since CN c49998d the Claude client is DACT's own HTTP code, with no SDK and
            // no packaged System.Text.Json 10. Check the SDK stays out and the client still builds a
            // Claude request inside the plugin context.
            Check(!File.Exists(Path.Combine(pluginDirectory, "Anthropic.dll")),
                "The removed Anthropic SDK is still packaged.");
            var aiType = plugin.GetType("DalamudActCompat.Ai.AiClient", throwOnError: true)!;
            using var claudeRequest = (HttpRequestMessage)aiType
                .GetMethod("CreateClaudeRequest", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, [HttpMethod.Post, "https://fixture.invalid/v1/messages", "fixture-key", "{\"model\":\"fixture\"}", null])!;
            Check(AssemblyLoadContext.GetLoadContext(aiType.Assembly) == context &&
                  claudeRequest.Headers.TryGetValues("x-api-key", out var keys) && keys.Single() == "fixture-key" &&
                  claudeRequest.Content?.Headers.ContentType?.MediaType == "application/json",
                "The AI client did not build a Claude request inside the plugin context.");
        }
        finally
        {
            context.Unload();
        }
        Console.WriteLine("Dalamud-like plugin load context: account JSON and AI client OK.");
    }

    private static bool ReferencesAssembly(string path, string name)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        return metadata.AssemblyReferences.Any(handle =>
            metadata.GetString(metadata.GetAssemblyReference(handle).Name) == name);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    // Mirrors Dalamud's ManagedLoadContext for plugins: deps.json first, then the plugin folder,
    // otherwise the default context (Dalamud itself, Lumina and the shared framework).
    private sealed class DalamudLikeContext(string mainAssembly)
        : AssemblyLoadContext("dact-plugin-load-context-test", isCollectible: true)
    {
        private readonly AssemblyDependencyResolver resolver = new(mainAssembly);
        private readonly string directory = Path.GetDirectoryName(mainAssembly)!;

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (assemblyName.Name is null or "Dalamud" or "Dalamud.Common" or "Lumina" or "Lumina.Excel") return null;
            var path = resolver.ResolveAssemblyToPath(assemblyName);
            if (path is not null && File.Exists(path)) return LoadFromAssemblyPath(path);
            var local = Path.Combine(directory, assemblyName.Name + ".dll");
            return File.Exists(local) ? LoadFromAssemblyPath(local) : null;
        }
    }
}
