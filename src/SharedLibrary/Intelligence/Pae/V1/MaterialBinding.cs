// Bharat Cinema OS - MaterialLibrary §3.2.
//
// Signed binding between a procedural asset (identified by its
// AssetRequest hash) and a locked material packet. The signed pair
// (RequestHashBlake2b, PacketId) is itself cache-keyed per §3.2:
// the AssetCache stores one rendered Blender material slot per
// (AssetId, MaterialId), reused in milliseconds on subsequent calls.
//
// Reason-trace Ns = "rcos.mat.binding".

namespace SharedLibrary.Intelligence.Pae.V1;

public sealed record MaterialBinding(
    string RequestHashBlake2b,
    MaterialPacketId PacketId,
    string PacketName,
    string RecipeHashBlake2b,
    string CreatedUtcIso,
    string BindingHashBlake2b,
    string SignatureHex)
{
    public const string SchemaTag = "rcos.mat.binding.v1";
}
