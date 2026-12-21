# Velopack

`Velopack.dll` is `lib/netstandard2.0/Velopack.dll` from the NuGet package
[Velopack 1.2.161](https://www.nuget.org/packages/Velopack/1.2.161) (MIT, Velopack Ltd., licence text in
`LICENSES/velopack.txt`), unchanged; the package's SHA-512 was the one nuget.org lists. The same version as `vpk`, which
packs the installers (`docs/distribution.md`). Only release builds for Windows, Linux and macOS carry it (define constraint
`DREAMFORGE_RELEASE`); only `Runtime/Update` uses it. Its dependencies come from elsewhere: Newtonsoft.Json from Unity's
package `com.unity.nuget.newtonsoft-json`, Microsoft.Win32.Registry from Unity's Mono.
