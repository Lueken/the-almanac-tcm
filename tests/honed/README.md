# Honed regression harness

Requires .NET 10, a Vintage Story 1.22 install, and an extracted
`OverhaullibLegacyCompat.dll` (tested with 1.2.15). No NuGet packages or game server needed.
From the TCM repository root in PowerShell:

```powershell
$env:VINTAGE_STORY = 'C:/path/to/Vintagestory'
dotnet build -c Debug
dotnet run --project tests/honed/HonedRegression.csproj -p:CoLegacyDll='C:/path/to/OverhaullibLegacyCompat.dll'
```

The test loads the compiled Debug TCM DLL. It applies its production generic postfix via
Harmony to a deterministic factory returning the real CO readonly struct. The factory
substitutes for world-dependent stat composition; these checks are not an in-game test.
It also sends 0/1/3 bonuses through real protobuf serialization and the client config handler.
The harness also exercises the server-configured stone oven gate and the compiled 1.22.7
cooling method with a fixed random draw. Salvage cases cover the 40-bit example,
worn and legacy items, zero refunds, stacked outputs, fitted Toolsmith heads and
Toolsmith's ingredient-less assembly recipe (the 0.6.6 crash).
Expected output: `PASS: 74 combat, configuration and salvage checks.`

See [NOTES.md](NOTES.md) for the diagnosis and required in-game smoke checks.

`Program.cs.txt` is compiled explicitly by the harness; TCM excludes all test C# output.
Downloaded dependencies and generated bin/obj files must not be committed.
