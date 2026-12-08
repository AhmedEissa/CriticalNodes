# Critical Nodes — C# / .NET WinForms

A native Windows port of [ringpackages/criticalnodes](https://github.com/ringpackages/criticalnodes/tree/master). The network calculations and legacy file formats are translated from the Ring application. The original application is by Mahmoud Samir Fayed.

## Run the Windows app

Extract `CriticalNodes-Windows-x64.zip` into a folder and double-click `CriticalNodes.WinForms.exe`. Keep the included `Networks` folder beside the executable to use the original sample networks. This self-contained build includes the .NET runtime; Ring, Qt, Microsoft Excel, database drivers, and a separate .NET installation are not required. The executable is unsigned, so Windows may display its normal unknown-publisher warning.

The app is for Windows x64. It opens a 16-node demonstration using the original area and radio-range defaults. The random layout uses .NET's generator, so its coordinates differ from Ring's generator even with the same seed.

In the working directory, `Run Critical Nodes.cmd` launches the published app. If no published build is present, it builds and launches from source instead.

## Use the network dashboard

Set Width, Height, Number of nodes, and Transmission range, then choose **Generate random network**. **Apply area and range** keeps existing nodes and changes every node's range; it does not change the node count.

Click a node in the graph or select a row in the Nodes table. The selected node's transmission area and links are highlighted. Drag it to update its position and recalculate the analysis. X, Y, and Range are editable in the table; other columns are calculated. The editor rejects nonfinite values and accepts numbers from 0 to 100000.

Red nodes are critical under the original global rule. Green nodes are intermediate, orange nodes are leaves, and gray nodes are isolated. The summary compares global, 1-hop, 2-hop, and 3-hop classifications. Hover over a long neighbor list to read its full contents. **Fit to view** scales the network to the available panel; turn it off for the original 1:1 coordinate view with scrollbars.

**Open** and **Save** support the original TXT and dBASE DBF networks. **Export to Excel** writes a real `.xlsx` workbook containing the original 20 summary metrics, a Nodes sheet, and a Connections sheet. The workbook uses numeric values, percentage formatting, styled headers, filters, and frozen header rows.

Keyboard shortcuts are Ctrl+O to open, Ctrl+S to save, Ctrl+E to export, and F1 for About. Unsaved edits are marked with `*` in the title. Opening another file, generating a replacement, or closing the app prompts to save those edits.

## File compatibility and calculation rules

TXT stores X and Y on separate lines and ignores blank lines. A missing final Y defaults to 0. TXT does **not** store radio ranges or area settings: opening it applies the current Transmission range. Use DBF when per-node ranges need to survive saving.

DBF stores `NODE_X`, `NODE_Y`, and `NODE_R` as the original numeric fields. Saving uses N(5,0) fields and floors fractional values, as the Ring source does. Values that do not fit the five-character numeric fields are rejected rather than truncated. Deleted records are skipped; malformed inputs are rejected. Saves use a same-directory temporary file before replacing the destination. All original sample files are included unchanged; similarly named TXT and DBF samples are not necessarily identical.

The desktop view accepts imported coordinate and range magnitudes up to 100000. Larger values are rejected before replacing the current network. Legacy negative values retain their calculation behavior; a zero or negative range is not drawn as a transmission circle.

The original calculation semantics are preserved rather than replaced with a different graph algorithm. Each node discovers outgoing neighbors using its own range. The source then builds links only from lower-index nodes to higher-index neighbors. The global rule excludes originally isolated nodes, gates candidates on degree greater than one, and checks reachability from the first surviving link. This agrees with articulation-point detection on connected networks with symmetric links. On disconnected networks, or with unequal ranges, it retains the source's legacy classifications; the label “Global” does not imply a corrected directed-graph or component-count algorithm. The original “Intermediate” statistic is non-critical count minus leaf count and therefore includes isolated nodes.

The port deduplicates wider hop neighborhoods without changing their membership or classification results. Reusable breadth-first search storage replaces the source's repeated edge scans, avoiding exponential neighborhood growth on dense networks.

## Build from source

Install a .NET 10 SDK. For Visual Studio, use a version that supports .NET 10 and enable **.NET desktop development**. Open `CriticalNodes.sln`; the startup project is `CriticalNodes.WinForms`. The UI layout is built in C# in `MainForm.Layout.cs`, rather than provided as a drag-and-drop Designer layout.

From PowerShell in this folder:

```powershell
# Build and run graph/file regression tests
.\build.ps1

# Also launch the real WinForms UI smoke tests
.\build.ps1 -UiTests

# Publish a self-contained Windows x64 app
.\build.ps1 -Publish
```

There are no third-party NuGet dependencies. Publishing may download Microsoft's runtime packs if they are not already cached. `global.json` accepts .NET 10 SDK feature bands from 10.0.100 onward.

The script disables the optional workload resolver and supplies missing Program Files environment paths only within its own process, then restores their original values. It also uses fresh build-server processes. This handles the SDK environment issues encountered on this device without installing mobile workloads or changing machine settings.

The executable also supports:

```powershell
.\CriticalNodes.WinForms.exe --open "Networks\net0.dbf"
.\CriticalNodes.WinForms.exe --shots "C:\Temp\criticalnodes-ui-tests"
```

`--shots` runs finite UI smoke tests, writes screenshots and a test log, and closes automatically. It is a test mode, not an unattended background service.

## Source layout and tests

`src/CriticalNodes.Core` contains `Node`, `NetworkSettings`, `NetworkStats`, and `Network`, plus `NetworkFiles` and `ExcelExporter`. It has no GUI dependency and can be reused from other .NET applications.

`src/CriticalNodes.WinForms` contains the dashboard controller, its C# layout, the painted interactive network canvas, the theme controls, the About dialog, and the original samples.

`tests/CriticalNodes.Tests` is a dependency-free console regression runner. It covers the original assertions, an independent reference implementation of the original repeated-edge rules, and 80 deterministic asymmetric/disconnected random graphs. It also checks empty and dense networks, all provided TXT/DBF samples, roundtrips, invalid files, deleted DBF rows, and XLSX package structure and cell values.

The validated build passed **127 regression checks with no failures**. The WinForms smoke suite exercises actual form controls, canvas mouse handlers, table editing, file loading, and export. Test logs and screenshots are written under `artifacts/` when the tests are run. The 300-node complete-graph test completed well below its ten-second limit on this device.

The upstream package metadata declares MIT License. `LICENSE` and `NOTICE.md` preserve the original author's attribution and explain the port's provenance. The unchanged upstream clone remains in `original/` in the local working directory; it is not needed to build and is omitted from the source delivery archive.
