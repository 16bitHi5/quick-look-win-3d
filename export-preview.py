import bpy
import sys

output = sys.argv[sys.argv.index("--") + 1]
bpy.ops.export_scene.gltf(
    filepath=output,
    export_format="GLB",
    export_animations=False,
    export_cameras=False,
    export_lights=False,
)
