# Build

No SDK: the C# 5 compiler that ships with Windows, against the game and BepInEx DLLs.

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /noconfig /target:library /nostdlib+ /optimize+ ^
  /out:SaboQoL.dll /r:<every DLL in Risk of Rain 2_Data\Managed> /r:<BepInEx\core\BepInEx.dll> ^
  /r:<BepInEx\core\0Harmony.dll> src\SaboRoR2.cs src\SaboAliados.cs
```

`#if SABO` blocks are sabo.gg's own stream features (not in this repo) and are left out of this build.
