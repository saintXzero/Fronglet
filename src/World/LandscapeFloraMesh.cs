using Fronglet.Props.Catalogue;
using Fronglet.Props.LandscapeFlora;

namespace Fronglet.World;

internal sealed partial class Hd2dWorldScene
{
    // One opaque, shadow-casting shared geometry per encountered silhouette. Bodies remain ordinary scene instances.
    private readonly MeshAsset?[] _floraMeshes=new MeshAsset?[FloraKey.Capacity];
    private int _floraMeshCount;
    private MeshAsset LandscapePlantAsset(FloraKey key)
    {
        if(_floraMeshes[key.Index] is {} held)return held;
        var shape=FloraGenerator.Build(key);
        // Keep geometry used by actual picking and occlusion. Do not write a plant mesh or a new ID into a save.
        var part=new Part("landscape-plant","flora-v1-"+key.Index,null,System.Numerics.Vector3.Zero,shape.Materials,shape.Surfaces);
        string digest=Codec.RenderKey(part);
        var result=new MeshAsset(UploadPlantOrProp(shape.Surfaces,shape.Materials),shape.Surfaces,shape.Bounds,digest,true);
        _floraMeshCount++;return _floraMeshes[key.Index]=result;
    }
    private void ReleaseLandscapePlantAssets()
    {
        foreach(var asset in _floraMeshes){if(asset!=null){asset.PickMesh?.Dispose();asset.Mesh.Dispose();}}
        Array.Clear(_floraMeshes);_floraMeshCount=0;
    }
}
