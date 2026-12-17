# QuickLook 3D Model Viewer — community fork

Two Windows [QuickLook](https://github.com/QL-Win/QuickLook) plugins for previewing 3D files and Gaussian splats in File Explorer. Select a file and press **Space**; drag to rotate, scroll to zoom, and right-drag to pan. In the model viewer, press **I** to toggle model information. The splat viewer supports free tumble and a **Reset view** button.

This is a community adaptation of [nisshi-dev/quick-look-win-3d](https://github.com/nisshi-dev/quick-look-win-3d), which brought [sawa-zen/quick-look-3d](https://github.com/sawa-zen/quick-look-3d)'s renderer to Windows. Thank you to those projects, the QuickLook authors, and all the library contributors whose work made this possible.

## Formats

| File | Preview |
| --- | --- |
| `.glb`, `.vrm`, `.vrma` | Interactive, including supported animation. |
| `.fbx` | Interactive; external textures may not load. |
| `.obj`, `.mtl` | Interactive OBJ with the referenced MTL and nearby textures where available. Selecting an MTL looks for its matching OBJ. |
| `.bvh` | Animated skeleton. |
| `.vox` | Interactive MagicaVoxel models with palette colors. Some scene and material effects may differ. |
| `.blend` | Saved thumbnail if present; interactive conversion if Blender is installed and can export the scene. |
| Gaussian splat `.ply`, `.splat`, `.spz`, `.ksplat` | Interactive 3D Gaussian splat preview using the separate splat plugin. Large files can take time to load. |
| Postshot `.psht` | Shows a same-named Gaussian-splat `.ply` in the same folder, if one exists; the project file itself is not decoded and the export may differ. |

The Blender conversion runs Blender in the background with automatic script execution disabled and exports a temporary GLB. Complex modifiers, materials, missing resources, and animation may not match Blender; animation is not currently exported. The original `.blend` is not modified. A failed conversion leaves the saved image visible when available. For OBJ, MTL and texture files must be accessible at their referenced paths. A viewer cannot display geometry absent from the model.

## Install

1. Install and run [QuickLook for Windows](https://github.com/QL-Win/QuickLook). The WebView2 runtime is also required.
2. Download `QuickLook.Plugin.Model3DViewer.qlplugin` and/or `QuickLook.Plugin.SplatPreview.qlplugin` from this fork's GitHub Releases, or build them below.
3. Select each `.qlplugin` in Explorer and press **Space**, then click **Install**.
4. Restart QuickLook. Select a supported file and press **Space**.

For `.blend` interactive previews, install Blender and associate `.blend` files with it or install it in the standard Blender Foundation Program Files directory.

## Build

Requires Windows, Node.js 20.19+ or 22.12+, and the .NET SDK (8 or later).

```powershell
cd renderer
npm ci
npm run build
cd ..
dotnet build QuickLook.Plugin.Model3DViewer.sln -c Release
cd Scripts
./pack-zip.ps1
cd ../SplatPreview/renderer
npm ci
npm run build
cd ..
dotnet build QuickLook.Plugin.SplatPreview.csproj -c Release
cd ../Scripts
./pack-splat.ps1
```

The packages are written to the repository root. The renderer tests use Playwright and Microsoft Edge: run `node test-bvh.cjs` and `node test-vox.cjs` from `renderer` after building. `test-obj.cjs` accepts a directory and base filename for an OBJ, MTL, and PNG test set. After installing both renderer dependencies, run `node test-viewer.cjs` from `SplatPreview/renderer` to test splat loading, full tumble and reset.

## Credits and licenses

- Windows plugin and original adaptation: [nisshi-dev/quick-look-win-3d](https://github.com/nisshi-dev/quick-look-win-3d).
- Original renderer: [sawa-zen/quick-look-3d](https://github.com/sawa-zen/quick-look-3d); see [renderer/UPSTREAM.md](renderer/UPSTREAM.md).
- QuickLook and the plugin template: [QL-Win/QuickLook](https://github.com/QL-Win/QuickLook) and [QuickLook.Plugin.HelloWorld](https://github.com/QL-Win/QuickLook.Plugin.HelloWorld).
- Rendering and model loading: [three.js](https://github.com/mrdoob/three.js), [three-vrm](https://github.com/pixiv/three-vrm), and [ZstdSharp](https://github.com/oleg-st/ZstdSharp).
- Gaussian splat rendering: [Spark](https://github.com/sparkjsdev/spark) by World Labs and its contributors.

This fork's code retains the original [MIT license](LICENSE). Dependency notices are in [THIRD_PARTY_LICENSES](THIRD_PARTY_LICENSES/). QuickLook, Blender, WebView2, and the libraries retain their respective licenses.
