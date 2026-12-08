# Source revision

The port is based on https://github.com/ringpackages/criticalnodes/tree/master at commit `913b0f5d5f0e5682a4a0576f1b17a7ab51211a31`, retrieved 8 December 2026. The unmodified shallow clone is in `original/`.

`network.ring` owns the graph model, distance-based outgoing neighbors, ordered undirected edge list, global first-edge flood fill, local hop rules, statistics, and TXT/DBF persistence. `gui.ring` owns the dashboard, editing, selection, dragging, and Excel summary export. `helpers.ring` defines the theme. `main.ring` starts a 16-node random network with area 1000 × 420 and range 175 using seed 59.

The Ring source uses each source node's range for outgoing neighbors but emits only edges from lower-index nodes to higher-index neighbors. Its global rule compares first-edge reachability with the count of originally non-isolated nodes. It is an articulation-point result for a connected symmetric graph, but disconnected graphs and unequal ranges have legacy behavior. Preserve these rules rather than silently changing the mathematics.

Package metadata declares MIT License and credits Mahmoud Fayed. No standalone license file is included in the upstream tree.

The port targets .NET 10, which is installed on this device. The installed SDK's mobile-workload resolver throws an unrelated initialization exception; build.ps1 disables that resolver only for its process and restores the original environment afterward. No workload installation or global SDK configuration changes are needed.

Implementation references: https://learn.microsoft.com/en-us/dotnet/desktop/winforms/overview/ and https://learn.microsoft.com/en-us/office/open-xml/spreadsheet/structure-of-a-spreadsheetml-document .
