# VoxelSpace Lab

Build a 3D model from aligned 2D maps. Each filled pixel contributes a depth interval in one layer. Multiple layers can put several separate intervals on the same viewing ray, leaving air between tracks, hulls and other parts.

## Run

Open the repository solution in Visual Studio with the .NET Framework 4.0 targeting pack and set **VoxelSpaceLab** as the startup project. The C# application uses WinForms and System.Drawing. It has no external package dependencies. Keep the copied Samples folder next to the executable.

The camera uses orthographic projection with a CPU triangle rasterizer and a shared depth buffer. Drag to orbit, use the wheel to zoom, and click **Home** to reset. **Single span** shows how a single interval fills gaps. **Exploded view** separates the sample parts. Both affect only the preview.

| Sample | Input PNGs | Layers | Triangles | Try this |
| --- | ---: | ---: | ---: | --- |
| [Kestrel 101](Samples/Kestrel101/) | 13 | 8 | 188,976 | Click Front, then toggle Single span. Probe (139, 116) for the tracks and hull. |
| [ScoutSub](Samples/ScoutSub/) | 5 | 3 | 138,548 | Probe (144, 96) for two gaps of about 20.79 pixels. |

![Kestrel 101](Previews/Kestrel101.png)
![ScoutSub](Previews/ScoutSub_3Layers.png)

## Create a model

1. Choose **New from PNG**. Select a color map and a thickness map. Cancel the third picker to use a neutral offset map. Use aligned images with the same dimensions, up to 320 pixels per side.
2. Black in the thickness map leaves air. White gives the maximum full thickness, specified as a percentage of the longer image dimension. Alpha below 128 in either the color or thickness map leaves air.
3. Set the center depth in source pixels. With offset enabled, gray 128 keeps the center fixed. White moves it toward the original viewer, black moves it away. **Paint** edits the offset map. **Apply** enables the result.
4. Use **Add PNG** for another component or **Mirror** to duplicate a layer with reversed depth. Up to eight layers are supported. The X/Y probe lists the intervals in source coordinates, independently of the camera.
5. Save a v0.3 JSON project to keep all layers, including hidden ones. **Export GLB** writes visible meshes at their assembled positions, with normals and linear vertex colors. **32 directions** exports an [8 by 4 transparent sprite sheet](Previews/Kestrel101_32.png) with 192-pixel cells in clockwise order starting downward.

Each layer shares colors across its front and back. Intersecting layers stay separate. The sample tank uses the names of the original turret, gun and roof layers to group them under TurretPivot. Its tracks and wheels share geometry. The sprite sheet contains the complete vehicle in each frame.

## Command-line checks

Run these commands from the VoxelSpaceLab folder in a Visual Studio Developer PowerShell. The test generates both sample projects, GLBs, rasterized previews and the tank sprite sheet. It checks project round trips, triangle counts and gaps along the probe rays. Use a separate output directory for generated files.

```powershell
MSBuild.exe .\VoxelSpaceLab.csproj /p:Configuration=Release
$lab = ".\bin\Release\VoxelSpaceLab.exe"
$test = Start-Process $lab -ArgumentList "--test TestOutput" -Wait -PassThru
if ($test.ExitCode -ne 0) { throw "Sample checks failed" }
Start-Process $lab -ArgumentList "TestOutput\Kestrel101.json TestOutput\Copy.glb" -Wait
```

Optional geometry checks use Blender in a separate background process. They verify topology, orientation, vertex colors, ray intersections and the tank turret hierarchy.

```powershell
Set-Location TestOutput
blender --background --factory-startup --python-exit-code 1 --python ..\Tests\tank_verify.py
blender --background --factory-startup --python-exit-code 1 --python ..\Tests\verify.py
```
