// KAN-355 — RenderPathSample
//
// Drives RealtimeRenderPathPlanner for the canonical Kurukshetra
// hero shot (S001 / Arjuna) at the Epic scale tier, then writes:
//
//   samples/kan-355/render-path.json             signed bundle
//   samples/kan-355/render-path-tampered.json    verify=false (backend swapped)
//   samples/kan-355/render-eevee-vulkan.py       Blender 4.5 view-source script
//
// Fails the process if any verify fails or the tampered companion verifies.

using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.RenderPath.V1;
using SharedLibrary.Intelligence.WorldSynthesis.V1;
using SharedLibrary.Receipts;

const string OutputRoot = "samples/kan-355";
Directory.CreateDirectory(OutputRoot);

var jsonOpts = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = null,
    DictionaryKeyPolicy = null,
    NumberHandling = JsonNumberHandling.Strict,
    Converters = { new JsonStringEnumConverter() },
};

RealtimeRenderPathBundle bundle;
try
{
    bundle = RealtimeRenderPathPlanner.Plan(
        jobId: "job_kan_355_kurukshetra",
        worldId: "kurukshetra",
        shotId: "S001",
        scaleTier: WorldScaleTier.Epic,
        heroCollectionTag: "hero_arjuna",
        d: ReceiptKeys.D, eExp: ReceiptKeys.E, n: ReceiptKeys.N);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"kan-355|plan-failed|{ex.Message}");
    return 1;
}

if (!RenderPathBundleSigner.Verify(bundle, ReceiptKeys.E, ReceiptKeys.N))
{
    Console.Error.WriteLine("kan-355|verify-failed");
    return 1;
}

File.WriteAllText(Path.Combine(OutputRoot, "render-path.json"), JsonSerializer.Serialize(bundle, jsonOpts));

var draft = bundle with { RenderScriptHashBlake2b = "", PathHashBlake2b = "", SignatureHex = "" };
byte[] script = EeveeRenderScriptEmitter.Emit(draft);
if (EeveeRenderScriptEmitter.Hash(script) != bundle.RenderScriptHashBlake2b)
{
    Console.Error.WriteLine("kan-355|script-hash-mismatch");
    return 1;
}
File.WriteAllBytes(Path.Combine(OutputRoot, "render-eevee-vulkan.py"), script);

var tampered = bundle with { Backend = RenderEngineBackend.EeveeNextOpenGl };
if (RenderPathBundleSigner.Verify(tampered, ReceiptKeys.E, ReceiptKeys.N))
{
    Console.Error.WriteLine("kan-355|tamper-detection-failed");
    return 1;
}
File.WriteAllText(Path.Combine(OutputRoot, "render-path-tampered.json"), JsonSerializer.Serialize(tampered, jsonOpts));

Console.WriteLine("kan-355|ok");
Console.WriteLine($"kan-355|engine={bundle.EnginePinVersion}|backend={bundle.Backend}|view={bundle.Color.ViewTransform}|display={bundle.Color.DisplayDevice}");
Console.WriteLine($"kan-355|pathHash={bundle.PathHashBlake2b}");
Console.WriteLine($"kan-355|scriptHash={bundle.RenderScriptHashBlake2b}");
Console.WriteLine($"kan-355|budget=fps={bundle.Budget.TargetFps}|targetMs={bundle.Budget.TargetFrameMillis}|warmMs={bundle.Budget.WarmCacheFrameMillis}|coldMs={bundle.Budget.ColdStartBudgetMillis}");
Console.WriteLine($"kan-355|lights={bundle.Lights.Length}|lookdev={bundle.LookDev.Lookdev}");
return 0;
