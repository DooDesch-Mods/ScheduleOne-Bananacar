# Banana sneaker assets

| File | Content |
|---|---|
| `sneaker.bin` | Meshes LOD0-LOD3, both shoes in one mesh, bone names, bind poses |
| `sneaker_albedo.png` | 2048, sRGB |
| `sneaker_normal.png` | 2048, linear, tangent space, green = up (OpenGL / Unity) |
| `sneaker_mask.png` | 2048 RGBA, linear: R metallic, G occlusion, B 0, A smoothness |
| `sneaker_icon.png` | 512, transparent item icon |
| `emblem.png` | 1024, transparent banana emblem, based on the Lucide "banana" icon (ISC licence) |

All submeshes and LODs use the same three textures. Left and right shoe share the UVs
(mirrored), except for the emblem areas on tongue, sides and sole: there the right shoe has its own UVs, so every emblem
reads the same way round.

## sneaker.bin

Little-endian, no padding between fields.

```
char[4]  "BNSH"
int32    version = 1
int32    boneCount = 41
int32    lodCount = 4
boneCount x { uint16 byteLength; UTF-8 name }          e.g. "mixamorig:LeftFoot"
boneCount x float32[16]                                bind pose, row-major: m00 m01 m02 m03 m10 ... m33

lodCount x {
  int32      vertexCount (below 65536)
  int32      submeshCount = 2
  float32[3] x vertexCount    position
  float32[3] x vertexCount    normal
  float32[4] x vertexCount    tangent, w = bitangent sign
  float32[2] x vertexCount    uv0, v = 0 at the bottom
  uint8[4]   x vertexCount    bone indices, heaviest first
  float32[4] x vertexCount    bone weights, sum 1, at most three used
  submeshCount x { int32 indexCount; uint16[indexCount] }    triangles, clockwise = front (Unity)
}
```

Submesh 0 = upper, tongue, laces, eyelets, pull loop. Submesh 1 = midsole, air units, outsole.

## Space

- Same mesh-local space as the vanilla `Sneakers_LOD0..3` meshes: 1 unit = 100 m, Z up, toes to +Y. The Armature
  scale of 100 brings it to metres. Do not rescale or rotate.
- Bone indices refer to the vanilla order of the avatar SMR (`IAttachmentAnchorProvider.GetBones()`), which is also the
  order of the name list. The bind poses equal the vanilla ones, so `mesh.bindposes` can be copied from the vanilla mesh.
- Used bones: 32 LeftLeg, 33 LeftFoot, 34 LeftToeBase, 37 RightLeg, 38 RightFoot, 39 RightToeBase.

## Loading

1. Clone the vanilla avatar object `avatar objects/clothing/shoes/sneakers/Sneakers` and replace `sharedMesh` of
   `Sneakers_LOD0..3`. The clone keeps the LODGroup, the bone binding, `rootBone` (none), the bounds and
   `_footSizeReduction = 0.4`. The shoe is fitted to that reduction; without it the toes of the full-size foot come
   closer to the shell than intended.
2. Set `quality = SkinQuality.Bone4` on all four renderers. The mesh has up to three weights per vertex; vanilla uses two
   bones on LOD0 and one bone on LOD1-3, and one bone creases the collar when the ankle bends. The Low and Medium quality
   levels cap skinning at two bones.
3. Give every renderer two materials (the vanilla colour mapping addresses material 0 and 1). One material may be used
   twice.
4. The vanilla colour mapping writes the item colour into `_BaseColor`. Keep that colour white and the item not
   colourable, otherwise the texture is tinted.
5. The mesh has no blend shapes. Vanilla does not drive the ones on its sneakers either.

## Material: `Universal Render Pipeline/Lit`, metallic workflow

| Property | Value |
|---|---|
| `_BaseMap` and `_MainTex` | `sneaker_albedo.png` |
| `_BumpMap` | `sneaker_normal.png`, `_BumpScale` 1 |
| `_MetallicGlossMap` | `sneaker_mask.png` |
| `_OcclusionMap` | `sneaker_mask.png` (the shader reads G), `_OcclusionStrength` 1 |
| `_BaseColor` | white |
| `_Smoothness` | 1 (multiplies the alpha channel; the vanilla sneaker material has 0) |
| `_SmoothnessTextureChannel` | 0 |
| Keywords | `_NORMALMAP`, `_METALLICSPECGLOSSMAP`, `_OCCLUSIONMAP` |

- Vanilla materials use this keyword combination on the same shader.
- Create the normal and mask textures as linear: `new Texture2D(2, 2, TextureFormat.RGBA32, true, true)` before
  `LoadImage`. The albedo is sRGB (last argument `false`). Mipmaps on, trilinear, `anisoLevel` 4 or more.
- Uncompressed, each texture takes about 22 MB with mipmaps. `Compress(true)` is an option for albedo and mask; on the
  normal map DXT blocks are likely to show in the glossy parts.
