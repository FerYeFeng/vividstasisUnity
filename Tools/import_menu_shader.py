"""Convert the original menu heat-haze shader with the shared GLSL converter."""
import pathlib
from import_effect_assets import shader

project = pathlib.Path(__file__).resolve().parents[1]
source = pathlib.Path(r"E:\Documents\Codex\2026-10-12\ban\work\fidelity")
name = "_filter_heathaze_shader"
(project / f"Assets/Shaders/Original/{name}.shader").write_text(
    shader(name, (source / f"{name}_GLSL_Fragment.txt").read_text()), encoding="utf-8")
