# Field assets: sources and licences

All sources are CC0 1.0 (public domain); no attribution is required, listed here for the record.
Skies are processed by `blender/build_sky.py`, everything else by `blender/build_field.py` (resizing, tone encoding, impostor and leaf-card rendering, decimation).

| Game asset (assets/field/) | Source | Site |
|---|---|---|
| tex/sky_midday_* | Kloofendal 48d Partly Cloudy (Pure Sky), 8k HDR | https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky |
| tex/sky_afternoon_* | Table Mountain 1 (Pure Sky), 8k HDR | https://polyhaven.com/a/table_mountain_1_puresky |
| tex/sky_golden_* | Table Mountain 2 (Pure Sky), 8k HDR | https://polyhaven.com/a/table_mountain_2_puresky |
| tex/sky_sunset_* | Kloppenheim 06 (Pure Sky), 8k HDR | https://polyhaven.com/a/kloppenheim_06_puresky |
| tex/sky_overcast_* | Kloofendal Overcast (Pure Sky), 8k HDR | https://polyhaven.com/a/kloofendal_overcast_puresky |
| tex/sky_night_* | Qwantani Night (Pure Sky), recoloured, town light removed, 8k HDR | https://polyhaven.com/a/qwantani_night_puresky |
| tex/mown_* | Grass001, 2K JPG | https://ambientcg.com/a/Grass001 |
| tex/rough_* | Grass004, 2K JPG | https://ambientcg.com/a/Grass004 |
| tex/dirt_1k | Grass Path 2, 2k | https://polyhaven.com/a/grass_path_2 |
| tex/asphalt_* | Asphalt 02, 2k | https://polyhaven.com/a/asphalt_02 |
| broad tree (models/broad_*, tex/broad_*, row 1 of tex/trees_*) | Jacaranda Tree, 1k blend | https://polyhaven.com/a/jacaranda_tree |
| fir (models/fir_*, tex/fir_*, row 2) | Fir Tree 01, 1k blend | https://polyhaven.com/a/fir_tree_01 |
| small tree (models/small_*, tex/small_*, row 3) | Tree Small 02, 1k blend | https://polyhaven.com/a/tree_small_02 |
| tex/noise.png, props, windsock, terrain, grass blades | made for this project | - |

Source folder layout for a rebuild: `<asset>/<asset>.blend` plus `textures/` for trees,
`grass_path_2_Diffuse.jpg`, `asphalt_02_Diffuse.jpg`, `asphalt_02_nor_gl.jpg`, and the unpacked `Grass001/`, `Grass004/` zips.
Licences: https://polyhaven.com/license and https://docs.ambientcg.com/license/
