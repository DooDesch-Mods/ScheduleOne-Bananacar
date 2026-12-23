using System.Text;
using UnityEngine;

namespace Bananacar;

/// <summary>
/// Puts the mod's own sneaker on a copy of the game's sneaker object. The mesh is skinned to the same bones as the
/// game's, so only mesh and materials change. File layout: assets/FORMAT.md.
/// </summary>
internal static class BananaSneaker
{
    internal static void Apply(SkinnedMeshRenderer[] renderers)
    {
        var meshes = ReadMeshes();
        var material = Dress(renderers[0].sharedMaterials[0]);
        int swapped = 0;
        foreach (var renderer in renderers)
        {
            var name = renderer.gameObject.name;
            int lod = name.Length > 0 ? name[^1] - '0' : -1;
            if (lod < 0 || lod >= meshes.Length)
            {
                BananacarMod.Log.Warning($"Sneaker renderer {name} has no banana mesh and keeps the game's.");
                continue;
            }
            renderer.sharedMesh = meshes[lod];
            renderer.sharedMaterials = new[] { material, material };
            renderer.quality = SkinQuality.Bone4;
            swapped++;
        }
        if (swapped != meshes.Length)
            throw new InvalidOperationException($"Only {swapped} of {meshes.Length} sneaker meshes found their renderer.");
    }

    private static Material Dress(Material original)
    {
        var material = new Material(original) { name = "Bananacar_sneaker", hideFlags = HideFlags.DontUnloadUnusedAsset };
        var albedo = BananaOutfitArt.Load("sneaker_albedo.png", linear: false);
        var normal = BananaOutfitArt.Load("sneaker_normal.png", linear: true);
        var mask = BananaOutfitArt.Load("sneaker_mask.png", linear: true);
        material.SetTexture("_BaseMap", albedo);
        material.SetTexture("_MainTex", albedo);
        material.SetTexture("_BumpMap", normal);
        material.SetFloat("_BumpScale", 1f);
        material.SetTexture("_MetallicGlossMap", mask);
        material.SetTexture("_OcclusionMap", mask);
        material.SetFloat("_OcclusionStrength", 1f);
        material.SetFloat("_Smoothness", 1f);
        material.SetFloat("_SmoothnessTextureChannel", 0f);
        material.SetColor("_BaseColor", Color.white);
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.EnableKeyword("_OCCLUSIONMAP");
        return material;
    }

    private static Mesh[] ReadMeshes()
    {
        using var stream = typeof(BananaSneaker).Assembly.GetManifestResourceStream("Bananacar.assets.sneaker.bin")
            ?? throw new InvalidOperationException("The embedded sneaker.bin is missing.");
        using var reader = new BinaryReader(stream, Encoding.UTF8);
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "BNSH" || reader.ReadInt32() != 1)
            throw new InvalidOperationException("sneaker.bin has an unknown format.");
        int bones = reader.ReadInt32(), lods = reader.ReadInt32();
        for (int i = 0; i < bones; i++) reader.ReadBytes(reader.ReadUInt16());
        var bindPoses = new Matrix4x4[bones];
        for (int i = 0; i < bones; i++)
        {
            var matrix = new Matrix4x4();
            for (int row = 0; row < 4; row++)
            matrix.SetRow(row, new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
            bindPoses[i] = matrix;
        }

        var meshes = new Mesh[lods];
        for (int lod = 0; lod < lods; lod++)
        {
            int count = reader.ReadInt32(), submeshes = reader.ReadInt32();
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var tangents = new Vector4[count];
            var uvs = new Vector2[count];
            var weights = new BoneWeight[count];
            for (int i = 0; i < count; i++) vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++) normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++) tangents[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++) uvs[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            var indices = reader.ReadBytes(count * 4);
            for (int i = 0; i < count; i++)
                weights[i] = new BoneWeight
                {
                    boneIndex0 = indices[i * 4], boneIndex1 = indices[i * 4 + 1],
                    boneIndex2 = indices[i * 4 + 2], boneIndex3 = indices[i * 4 + 3],
                    weight0 = reader.ReadSingle(), weight1 = reader.ReadSingle(),
                    weight2 = reader.ReadSingle(), weight3 = reader.ReadSingle(),
                };

            var mesh = new Mesh { name = $"Bananacar_sneaker_LOD{lod}", hideFlags = HideFlags.DontUnloadUnusedAsset };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uvs;
            mesh.boneWeights = weights;
            mesh.bindposes = bindPoses;
            mesh.subMeshCount = submeshes;
            for (int sub = 0; sub < submeshes; sub++)
            {
                var triangles = new int[reader.ReadInt32()];
                for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadUInt16();
                mesh.SetTriangles(triangles, sub);
            }
            mesh.RecalculateBounds();
            meshes[lod] = mesh;
        }
        return meshes;
    }
}
