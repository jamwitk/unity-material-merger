# Material Merger — Unity Editor Tool

A small Unity **EditorWindow** utility that merges an object’s sub-mesh materials into a **single material + texture atlas**, while **preserving tiling/offset and UV wrapping**. This is useful when you want to reduce draw calls or prepare meshes for export/optimization without losing how textures were originally mapped.

## Features

- **One-click merge** for the currently selected GameObject
- Creates a **texture atlas** from the object’s materials
- Rebuilds mesh UVs to preserve:
  - **Tiling** (texture scale)
  - **Offset**
  - **UV wrapping** behavior (works with tiled UVs)
- Supports common texture properties:
  - Built-in/Standard workflows (`_MainTex`)
  - URP workflows (`_BaseMap`)
- Outputs a **new merged mesh** (does not modify the original mesh in-place)

## Requirements

- Unity **2022.3+** (should work on earlier versions too, but this is the tested baseline)
- The selected GameObject must have:
  - `MeshFilter`
  - `MeshRenderer`
- Source materials should use a main/base texture for best results.

## Installation

### Option A: Unity Package Manager (Git URL)

1. In Unity, open **Window → Package Manager**
2. Click **+ → Add package from git URL…**
3. Paste your repository URL:
   - `https://github.com/jamwitk/unity-materialMerger.git`
4. Add the tool’s scripts under an **Editor** folder (Unity requirement for editor-only code).

### Option B: Manual

1. Download or clone the repository
2. Copy the tool folder into your project, e.g.:
   - `Assets/Editor/MaterialMerger/`

## Usage

1. In the **Hierarchy**, select a GameObject that has a **MeshRenderer** and **MeshFilter**
2. Open the tool:
   - **Tools → Merge Object Materials (Fix UVs)**
3. Click **Merge Materials**

The tool will generate:

- A **texture atlas** containing the packed textures
- A **new mesh** with updated UVs
- A **single merged material** referencing the atlas (project/asset saving behavior depends on your implementation and whether you add asset-writing)

## What it’s for (Typical Use Cases)

- Combine many sub-mesh materials into one for:
  - **Reduced draw calls**
  - **Runtime batching friendliness**
  - **Simpler asset pipelines**
- Fix cases where merging breaks visuals because materials had:
  - non-1×1 textures
  - tiling/offset values
  - UVs outside the 0–1 range (wrapped UVs)

## How it works (High-level)

1. Collects each sub-mesh’s main/base texture.
2. Packs them into a single atlas texture.
3. For each sub-mesh:
   - Computes the atlas rectangle for that texture.
   - Applies the original material’s **tiling/offset** to the mesh UVs.
   - Remaps UVs into the atlas rectangle.
4. Builds a new mesh using the updated UVs and combined triangles.

## Notes / Limitations

- **Only the “main” texture** is atlased (e.g., Base Color). If your shader uses additional maps (normal/metallic/emission), you’ll need to extend the tool to atlas those too.
- Meshes without UVs (or with unexpected UV layouts) may not merge as expected.
- Very large textures or many textures may exceed atlas constraints depending on your atlas size and padding.
- If your materials use custom shader properties (not `_MainTex` / `_BaseMap`), you may need to add support for those property names.

## Performance Considerations

- Atlas packing and mesh rebuilding are editor-time operations; they may be slow for high-poly meshes or many submeshes.
- Larger atlas sizes increase memory usage; pick a size appropriate to your content.

## Troubleshooting

### “No object selected!”

Select a GameObject in the Hierarchy/Scene and try again.

### “Object must have MeshRenderer and MeshFilter.”

The tool currently works on standard Mesh-based renderers. If you’re using `SkinnedMeshRenderer`, you’d need a separate path.

### Packing failed / Empty rects

- Check that source materials actually have readable textures assigned.
- Verify texture import settings allow reading if your implementation requires it.
- Reduce texture sizes or atlas size/padding.

## Roadmap Ideas (Optional)

- Support multiple texture sets (albedo + normal + metallic + emission atlases)
- Handle `SkinnedMeshRenderer`
- Save generated assets automatically (`.asset` mesh, `.png` atlas, `.mat` material)
- Add preview + per-material overrides in the window

## License

Choose a license before publishing (common choices: **MIT**, **Apache-2.0**).  
Add a `LICENSE` file at the repository root.

## Contributing

PRs and issues are welcome:

- Bug reports: include Unity version, shader pipeline (Built-in/URP/HDRP), and a repro asset if possible.
- Feature requests: describe the expected workflow and target platforms.

---
**Menu Path:** `Tools → Merge Object Materials`
