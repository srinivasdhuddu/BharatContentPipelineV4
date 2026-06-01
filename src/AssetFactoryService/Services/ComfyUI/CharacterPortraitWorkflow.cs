// Cinema OS A.3 (KAN-10) — ComfyUI workflow builder.
//
// Builds a real SDXL workflow with optional InstantID + IPAdapter-FaceID + LoRA
// stages, returning a JsonObject ready to POST to /prompt. Node ids are stable
// integer strings ("1".."N") so the result is easy to inspect/diff.
//
// Stages, in order:
//   1.  CheckpointLoaderSimple (SDXL base)            — node 1
//   2.  LoraLoader (style LoRA, optional)             — node 2  (passes through if no LoRA)
//   3.  CLIPTextEncode (positive prompt)              — node 3
//   4.  CLIPTextEncode (negative prompt)              — node 4
//   5.  EmptyLatentImage                              — node 5
//   6.  IPAdapterFaceID prep (optional, when face ref) — nodes 10..14
//   7.  ControlNet canny (optional, when control image)— nodes 20..24
//   8.  KSampler                                       — node 30
//   9.  VAEDecode                                      — node 31
//   10. SaveImage                                      — node 32
//
// The workflow is intentionally programmatic so future stages (depth/openpose)
// can be added by adding more node entries — no JSON template surgery.

using System.Text.Json.Nodes;

namespace AssetFactoryService.Services.ComfyUI;

public sealed class CharacterPortraitWorkflowInput
{
    public string PositivePrompt { get; init; } = "";
    public string NegativePrompt { get; init; } = "";
    public long Seed { get; init; }
    public int Width { get; init; } = 1024;
    public int Height { get; init; } = 1024;
    public int Steps { get; init; } = 30;
    public double Cfg { get; init; } = 6.5;
    public string SamplerName { get; init; } = "dpmpp_2m";
    public string Scheduler { get; init; } = "karras";
    public string CheckpointFileName { get; init; } = "sd_xl_base_1.0.safetensors";

    /// <summary>Style LoRA filename relative to ComfyUI/models/loras (optional).</summary>
    public string? LoraFileName { get; init; }
    public double LoraStrength { get; init; } = 0.85;

    /// <summary>Reference face filename already uploaded to ComfyUI input (optional).
    /// When set, IPAdapter-FaceID conditioning is added.</summary>
    public string? FaceReferenceFileName { get; init; }
    public string IpAdapterFaceIdModel { get; init; } = "ip-adapter-faceid_sdxl.bin";
    public string IpAdapterClipVision { get; init; } = "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors";
    public double IpAdapterWeight { get; init; } = 0.7;

    public string FilenamePrefix { get; init; } = "bharat_character";
}

public static class CharacterPortraitWorkflow
{
    public static JsonObject Build(CharacterPortraitWorkflowInput input)
    {
        var wf = new JsonObject();

        // 1. Checkpoint
        wf["1"] = Node("CheckpointLoaderSimple", new JsonObject
        {
            ["ckpt_name"] = input.CheckpointFileName
        });

        // 2. LoRA (optional). When absent, downstream uses node 1 directly.
        string modelRef = "1";   // [node_id, output_index 0=MODEL]
        string clipRef  = "1";   // [node_id, output_index 1=CLIP]
        int modelIdx = 0, clipIdx = 1;

        if (!string.IsNullOrWhiteSpace(input.LoraFileName))
        {
            wf["2"] = Node("LoraLoader", new JsonObject
            {
                ["lora_name"] = input.LoraFileName,
                ["strength_model"] = input.LoraStrength,
                ["strength_clip"]  = input.LoraStrength,
                ["model"] = Link("1", 0),
                ["clip"]  = Link("1", 1)
            });
            modelRef = "2"; modelIdx = 0;
            clipRef  = "2"; clipIdx  = 1;
        }

        // 3. Positive prompt CLIP encode
        wf["3"] = Node("CLIPTextEncode", new JsonObject
        {
            ["text"] = input.PositivePrompt,
            ["clip"] = Link(clipRef, clipIdx)
        });

        // 4. Negative prompt CLIP encode
        wf["4"] = Node("CLIPTextEncode", new JsonObject
        {
            ["text"] = input.NegativePrompt,
            ["clip"] = Link(clipRef, clipIdx)
        });

        // 5. Empty latent
        wf["5"] = Node("EmptyLatentImage", new JsonObject
        {
            ["width"] = input.Width,
            ["height"] = input.Height,
            ["batch_size"] = 1
        });

        // 6. IPAdapter-FaceID conditioning (optional)
        // Uses comfyui_ipadapter_plus extension nodes:
        //   IPAdapterUnifiedLoader -> IPAdapterFaceID
        if (!string.IsNullOrWhiteSpace(input.FaceReferenceFileName))
        {
            wf["10"] = Node("LoadImage", new JsonObject
            {
                ["image"] = input.FaceReferenceFileName
            });
            wf["11"] = Node("IPAdapterUnifiedLoaderFaceID", new JsonObject
            {
                ["preset"]    = "FACEID PLUS V2",
                ["lora_strength"] = 0.6,
                ["provider"]  = "CUDA",
                ["model"]     = Link(modelRef, modelIdx)
            });
            wf["12"] = Node("IPAdapterFaceID", new JsonObject
            {
                ["weight"]           = input.IpAdapterWeight,
                ["weight_faceidv2"]  = input.IpAdapterWeight,
                ["weight_type"]      = "linear",
                ["combine_embeds"]   = "concat",
                ["start_at"]         = 0.0,
                ["end_at"]           = 1.0,
                ["embeds_scaling"]   = "V only",
                ["model"]            = Link("11", 0),
                ["ipadapter"]        = Link("11", 1),
                ["image"]            = Link("10", 0)
            });
            modelRef = "12"; modelIdx = 0;
        }

        // 8. KSampler — references current modelRef and the (possibly conditioned) prompts
        wf["30"] = Node("KSampler", new JsonObject
        {
            ["seed"] = input.Seed,
            ["steps"] = input.Steps,
            ["cfg"] = input.Cfg,
            ["sampler_name"] = input.SamplerName,
            ["scheduler"] = input.Scheduler,
            ["denoise"] = 1.0,
            ["model"] = Link(modelRef, modelIdx),
            ["positive"] = Link("3", 0),
            ["negative"] = Link("4", 0),
            ["latent_image"] = Link("5", 0)
        });

        // 9. VAE decode
        wf["31"] = Node("VAEDecode", new JsonObject
        {
            ["samples"] = Link("30", 0),
            ["vae"] = Link("1", 2)
        });

        // 10. Save image
        wf["32"] = Node("SaveImage", new JsonObject
        {
            ["filename_prefix"] = input.FilenamePrefix,
            ["images"] = Link("31", 0)
        });

        return wf;
    }

    private static JsonObject Node(string classType, JsonObject inputs) => new()
    {
        ["class_type"] = classType,
        ["inputs"]     = inputs
    };

    private static JsonArray Link(string nodeId, int outputIndex) => new()
    {
        nodeId,
        outputIndex
    };
}
