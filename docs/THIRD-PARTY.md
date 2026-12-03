# Third-party components

This project uses the following local build/runtime components. Their licenses remain in force independently of the ZENTROFUSE source license. Copies are bundled in the installed `Licenses` directory.

| Component | Purpose | License / source |
| --- | --- | --- |
| .NET 10 runtime, WPF / Windows Desktop | Native application runtime | MIT and included third-party notices; https://github.com/dotnet/runtime and https://github.com/dotnet/wpf |
| Konscious.Security.Cryptography.Argon2 1.3.1 | Argon2id KDF | MIT, Copyright 2017 Keef Aragon; https://github.com/kmaragon/Konscious.Security.Cryptography |
| Konscious.Security.Cryptography.Blake2 1.1.1 | Argon2 dependency | Same source project / MIT |
| C#/WinRT and Windows SDK .NET projection | Windows Hello interop | MIT for C#/WinRT; Windows SDK redistribution terms for SDK projections; https://github.com/microsoft/CsWinRT and https://aka.ms/WinSDKLicenseURL |
| Inno Setup 7.1.1 (build tool only) | EXE installer compiler/stub | Inno Setup License, permits use including commercial applications; https://jrsoftware.org/ and the bundled compiler LICENSE.TXT |

The application makes no runtime requests to these websites. The Windows SDK license is available at its upstream URL; the compiler includes its original copyright notices in its installer stub. Dependency package versions and integrity hashes are committed in `packages.lock.json` files. Build tooling and operating-system components are not claimed to be original ZENTROFUSE work.
