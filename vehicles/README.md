# Vehicle repository

Place the exported platform ZIPs directly in `vehicles/<model>/` or in its
`releases/` subdirectory. File names must end in `-win.zip`, `-linux.zip`, or
`-macos.zip`. Each ZIP must contain a root `manifest.json` and a `.carbundle`
under the matching platform directory.

`python tools/build_vehicle_manifests.py` generates `manager/manifest.json`
from the newest version in the folder. For that version, upload one ZIP per
supported platform and use the same metadata in each ZIP. Download links are
relative to the repository root and work with both GitHub and its Codeberg
mirror. The manifest shows the size of the first available platform archive
in Windows, Linux, macOS order.

The generator copies `preview.png`, `readme-ru.md`, and `readme-en.md` from the
selected ZIPs when present. Existing manager files are used when the ZIPs
omit them. To retire a vehicle, remove its manager manifest along with its
archives.

To generate one model locally, run
`python tools/build_vehicle_manifests.py --model VAZ_2101`. Run
`python tools/build_pluginsdb.py` after generation to refresh the shared index.

In GitHub Actions, open **Vehicle manifests** → **Run workflow**. Enter the
exact folder name under `vehicles/` in **model**, or leave it empty to process all
models. Runs on `main` publish the generated files and the updated index.
The workflow also runs automatically for vehicle archive changes on `main`
and validates those changes in pull requests.
