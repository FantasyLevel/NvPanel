# Third-Party Notices

NV Panel is an independent third-party user interface. It is not affiliated with,
endorsed by, or sponsored by NVIDIA Corporation. NVIDIA, GeForce, NVAPI and related
names are trademarks or registered trademarks of NVIDIA Corporation.

NV Panel does not redistribute any NVIDIA binaries. At runtime it calls the
`nvapi64.dll` that is already installed as part of the NVIDIA display driver on the
target computer.

## Reference material used during development

The following open-source projects were used as references for NVAPI function IDs,
structure layouts, DRS setting IDs and value semantics. No source code or binaries
from these projects are included in NV Panel. NV Panel's implementation is an
independent C# / WinUI 3 implementation written for .NET 8.

### NvAPIWrapper

- Project: https://github.com/falahati/NvAPIWrapper
- License: GNU Lesser General Public License v3.0 (LGPL-3.0)
- Use: reference for NVAPI function IDs, delegate signatures and native structure layouts.

### NVIDIA Profile Inspector

- Project: https://github.com/Orbmu2k/nvidiaProfileInspector
- License: MIT
- Copyright (c) 2016 Orbmu2k
- Use: reference for DRS setting IDs and the display labels/value semantics of setting options.

### Afterglow

- Project: https://github.com/minewefu/afterglow
- License: MIT
- Use: reference for the NVAPI `ClientFanCoolersGetStatus / GetControl / SetControl` fan control protocol, structure layout and restore-to-auto fallback logic (v1.1.0 fan page).

The MIT license of Afterglow is the same MIT terms reproduced below.

The MIT license of NVIDIA Profile Inspector applies to the reference data used above:

```
The MIT License (MIT)

Copyright (c) 2016 Orbmu2k

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Components bundled in the self-contained release

The portable application folder produced by `dotnet publish` contains the .NET 8
runtime and the Microsoft Windows App SDK 1.6 runtime so that no separate runtime
installation is required on the target computer. These components are distributed
under their respective licenses, including:

- .NET Runtime — MIT License, Copyright (c) .NET Foundation and Contributors
- Windows App SDK / WinUI 3 — MIT License, Copyright (c) Microsoft Corporation

NuGet package license information for these components is available from
https://www.nuget.org/ (packages `Microsoft.WindowsAppSDK`,
`Microsoft.Windows.SDK.BuildTools`, and the .NET 8 runtime packs).
