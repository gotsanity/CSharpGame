# .NET versions for the CSharpGame console project

Researched on 2026-11-30 from primary sources only. Bracketed numbers such as [S1] refer to the Sources list at the end.

## Summary

- **Newest GA release:** .NET 11.0.0, released 2026-11-10. It is an **STS** release, supported until 2028-11-14 [S1][S3][S5].
- **Newest LTS:** .NET 10. Latest patch is 10.0.15 with SDK 10.0.404, and it is **supported until 2028-11-14** [S1][S2][S3].
- **The two supported channels end on the same date.** Under the current policy, STS releases get 24 months of support and LTS releases get 36 months [S3]. So .NET 10 LTS (GA 2025-11-11) and .NET 11 STS (GA 2026-11-10) both reach end of support on 2028-11-14 [S1][S3].
- **No .NET 12 preview exists yet.** The releases index has no 12.0 channel [S1], and the dotnet/core `release-notes` folder has no `12.0` directory [S6]. The .NET 11 go-live RCs (RC1 to RC3) went out of support when 11.0.0 shipped on 2026-11-10 [S3].
- **.NET 8 (LTS) and .NET 9 (STS) both reached end of support on 2026-11-10**, 20 days ago [S1][S3][S7].

## Channel table

Data comes from the releases index [S1] and the per-channel `releases.json` files [S2][S4][S8][S9]. The support policy page [S3] confirms it.

| Channel | Type | Support phase | GA date | End of support | Latest patch (date) | Latest SDK | C# version |
|---|---|---|---|---|---|---|---|
| .NET 11 | STS | active | 2026-11-10 [S3][S5] | 2028-11-14 [S1][S3] | 11.0.0 (2026-11-10) [S4] | 11.0.100 [S4] | C# 15 [S4] |
| .NET 10 | LTS | active | 2025-11-11 [S2][S3] | 2028-11-14 [S1][S3] | 10.0.15 (2026-11-10) [S2] | 10.0.404 [S2] | C# 14 [S2] |
| .NET 9 | STS | eol | 2024-11-12 [S3][S7] | 2026-11-10 [S1][S3] | 9.0.23 (2026-11-10) [S8] | 9.0.321 [S8] | C# 13 [S8] |
| .NET 8 | LTS | eol | 2023-11-14 [S3][S9] | 2026-11-10 [S1][S3] | 8.0.34 (2026-11-10) [S9] | 8.0.428 [S9] | C# 12 [S9] |
| .NET 7 | STS | eol | 2022-11-08 [S3] | 2024-05-14 [S1][S3] | 7.0.20 (2024-05-28) [S1] | 7.0.410 [S1] | n/a |
| .NET 6 | LTS | eol | 2021-11-08 [S3] | 2024-11-12 [S1][S3] | 6.0.36 (2024-11-12) [S1] | 6.0.428 [S1] | n/a |
| .NET 5 | STS | eol | 2020-11-10 [S3] | 2022-05-10 [S1][S3] | 5.0.17 [S1] | 5.0.408 [S1] | n/a |
| .NET Core 3.1 and older | mixed | eol | n/a | 2022-12-13 or earlier [S1] | n/a | n/a | n/a |

The C# version is the `csharp-version` field of the GA or latest patch entry in each channel's `releases.json`.

Notes on the data:
- The index lists .NET 11 as `support-phase: "active"`, not `"preview"` [S1]. Its 11.0.0 entry includes security fixes. The release notes list CVEs fixed in that release, such as CVE-2026-105544 [S5].
- On 2026-10-25 there was an out-of-band security release: 10.0.14, 9.0.22, 8.0.33 and 11.0.0-rc.3 [S2][S4][S8][S9]. The following patch shipped on 2026-11-10.
- The metadata has some small inconsistencies:
  - The `csharp-version` field varies across the .NET 11 previews and RCs. For example, RC2 says 14.0 and RC3 says 15.0. The GA entry says 15.0 [S4].
  - Preview 5 of .NET 11 is listed in the GitHub README [S6] but not in `releases.json` [S4].
  - The .NET 9 `releases.json` has extra 9.0.0 entries dated 2024-12-03 (SDK 9.0.101). The README shows these were later SDK-only drops. 9.0.0 itself shipped on 2024-11-12 [S7].

## Local machine

From `dotnet --list-sdks`, `dotnet --list-runtimes` and `dotnet --info`, run on 2026-11-30. The OS is Windows 10.0.26200 (Windows 11), win-x64.

- **SDKs:** only **8.0.101**, in `C:\Program Files\dotnet\sdk`.
- **Runtimes:** Microsoft.NETCore.App, Microsoft.AspNetCore.App and Microsoft.WindowsDesktop.App, each at **6.0.26, 7.0.15 and 8.0.1**.
- **Host:** 8.0.1, x64. An x86 install also exists at `C:\Program Files (x86)\dotnet`.
- No `global.json` and no workloads.

Assessment:
- **Everything installed is out of support.** 6.0 and 7.0 reached end of support in 2024, and 8.0 on 2026-11-10 [S1][S3].
- The 8.0.101 SDK is the very first 8.0 feature-band build. It is 33 patch releases behind the final 8.0.34 [S9].
- **The installed SDK cannot target `net10.0` or `net11.0`.** An SDK can only build target frameworks up to its own major version.

## Recommendation

**Target `net10.0` (LTS, C# 14) and install the .NET 10 SDK, 10.0.404 or newer** [S2].

- **Support length:** .NET 10 and .NET 11 are supported until the same date, 2028-11-14 [S1][S3], so choosing 11 gives no extra support time. LTS is the conservative choice for a hobby project.
- **Maturity:** .NET 10 has a year of servicing behind it (15 patches) [S2]. .NET 11.0.0 is only 20 days old [S4]. Libraries that a terminal-UI game is likely to use (console and TUI rendering, input handling) are more likely to be tested against 10.
- **Pick `net11.0` instead** only if you want C# 15 features [S4]. The cost is a brand-new .0 release. Both choices need the same kind of install, since neither SDK is on this machine.
- **Plan for 2028:** both channels end on 2028-11-14 [S1][S3]. You will need to move to .NET 12 (expected to be the next LTS under the odd/even pattern [S3]) by then.
- **Install needed: yes.**
  - Install the .NET 10 SDK, for example `winget install Microsoft.DotNet.SDK.10` or from https://dotnet.microsoft.com/download/dotnet/10.0 [S6].
  - Optionally uninstall the end-of-life 6.0, 7.0 and 8.0 runtimes and the 8.0.101 SDK.
  - Add a `global.json` pinning SDK `10.0.404` with `rollForward: latestFeature`, so builds don't silently use the old SDK.

## Sources

- [S1] .NET release metadata index: https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json. Checked against the mirror https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/releases-index.json, which had identical values.
- [S2] .NET 10 `releases.json`: https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json
- [S3] .NET and .NET Core support policy: https://dotnet.microsoft.com/platform/support/policy/dotnet-core
- [S4] .NET 11 `releases.json`: https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json
- [S5] .NET 11.0.0 release notes: https://github.com/dotnet/core/blob/main/release-notes/11.0/11.0.0/11.0.0.md
- [S6] dotnet/core release notes: https://github.com/dotnet/core/tree/main/release-notes. The .NET 11 README is at https://github.com/dotnet/core/blob/main/release-notes/11.0/README.md.
- [S7] .NET 9 README: https://github.com/dotnet/core/blob/main/release-notes/9.0/README.md
- [S8] .NET 9 `releases.json`: https://builds.dotnet.microsoft.com/dotnet/release-metadata/9.0/releases.json
- [S9] .NET 8 `releases.json`: https://builds.dotnet.microsoft.com/dotnet/release-metadata/8.0/releases.json
