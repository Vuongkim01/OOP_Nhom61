# Local compiler harness without Unity

This tool compiles all `Assets/Scripts/**/*.cs` and `Assets/Editor/*.cs` with the installed .NET SDK and C# 8. It supplies small local Unity API stubs outside `Assets` to catch syntax errors, application/domain integration mismatches, and some incorrect API call shapes.

It **does not validate real Unity API compatibility, assembly imports, MonoBehaviour lifecycle, GUI layout, rendering, audio, Editor scene import, or Windows player builds**. Passing it is not a successful Unity build. Actual Unity 2022.3 LTS import, Play Mode and player build must still be checked in Unity Editor.

The optional executable runs ten catalog-loader checks through a public-field JSON surrogate. The surrogate is not Unity `JsonUtility`; these checks verify data/control flow under the surrogate only.

From the project root:

```powershell
dotnet build tools/CompileCheck/TamQuoc.CompileCheck.csproj
dotnet run --project tools/CompileCheck/TamQuoc.CompileCheck.csproj -- Assets/StreamingAssets
```

No packages are downloaded. Never move `UnityApiStubs.cs` into `Assets` or distribute it as Unity runtime code.
