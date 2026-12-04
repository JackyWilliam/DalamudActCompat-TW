using System.Net;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Text;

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

            // Cloud sign-in: request body serialized and response read inside the plugin context.
            string? requestBody = null;
            using var http = new HttpClient(new Handler(async request =>
            {
                requestBody = await request.Content!.ReadAsStringAsync();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"token":"fixture-token","tokenType":"Bearer","expiresAt":"2026-11-08T00:00:00Z","user":{"id":"u1","username":"fixture"},"keyEnvelope":null}""",
                        Encoding.UTF8, "application/json"),
                };
            })) { BaseAddress = new Uri("https://fixture.invalid/") };
            var apiType = plugin.GetType("DalamudActCompat.Infrastructure.Cloud.CloudApiClient", throwOnError: true)!;
            var api = Activator.CreateInstance(apiType, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                null, [http, false, null], null)!;
            var login = (Task)apiType.GetMethod("LoginAsync")!.Invoke(api,
                ["fixture", "fixture-password-1", "device-1", CancellationToken.None, null, false])!;
            await login;
            var response = login.GetType().GetProperty("Result")!.GetValue(login)!;
            Check(response.GetType().GetProperty("Token")!.GetValue(response) as string == "fixture-token" &&
                  requestBody?.Contains("\"username\":\"fixture\"", StringComparison.Ordinal) == true,
                "Cloud sign-in JSON did not round-trip inside a Dalamud-like plugin context.");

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
            (api as IDisposable)?.Dispose();
        }
        finally
        {
            context.Unload();
        }
        Console.WriteLine("Dalamud-like plugin load context: cloud JSON and AI client OK.");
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

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => send(request);
    }
}
