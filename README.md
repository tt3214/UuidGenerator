# UUID Generator

Makes UUIDs on your PC, offline, and shows what is inside any UUID. Part of Windows Utility Hub.
One small `.exe`, no administrator rights, no network access, nothing saved.

## What it does
- **Version 4** (random) and **version 7** (Unix time in milliseconds plus random bits, RFC 9562), 1 to 1000 at a time.
- Formats: `standard`, `UPPERCASE`, `no hyphens`, `{braces}`, `urn:uuid:...` and Base64 (the 16 bytes, 24 characters).
- **Copy** all lines, or **Save as TXT** (one per line, UTF-8).
- **Inspect**: paste a UUID in any of those formats (Base64 may be unpadded or URL-safe) to see its version, its variant and, for versions 1, 6 and 7, the time stored in it in local time and UTC. Decoding only: version 1 and 6 cannot be generated.
- The **Nil** (all zeros) and **Max** (all ones) values are shown for reference.

## How it works
- Randomness comes from the Windows cryptographic generator (`RandomNumberGenerator`). `System.Random` is never used.
- Version 4 has 122 random bits; the other 6 bits are the version and variant.
- Version 7 has a 48-bit millisecond timestamp, a 12-bit counter and 62 random bits. If more than one UUID is made in the same millisecond, or the clock stands still or steps back, the counter goes up (borrowing the next millisecond if it fills), so UUIDs from one run of the app always sort in the order they were made. Different computers or different runs are ordered by time only to the millisecond.
- A version 7 UUID reveals when it was made. Use version 4 if that matters.

## Limits
- UUID values are not secrets by themselves, but do not use them as passwords or access tokens unless you know the system treats them that way. Version 7 is guessable in its time part.
- Times shown for version 1 are as stored; the app cannot know whether the creating computer's clock was right.

## Build and test
```powershell
cd source; dotnet build -c Release       # bin\Release\net48\UuidGenerator.exe
cd ..\tests; dotnet run -c Release       # unit tests
```
Set `WUH_SAMPLE=1` to open with fixed made-up values (used for screenshots).

## Download and verify
- Download `UuidGenerator.exe` and `SHA256.txt` from the [latest release](https://github.com/tt3214/UuidGenerator/releases/latest).
- Check the file before running it: `(Get-FileHash .\UuidGenerator.exe -Algorithm SHA256).Hash` must equal the value in `SHA256.txt`.
- Or build it yourself from this source with the .NET SDK: `dotnet build source -c Release`, and run the tests with `dotnet run -c Release --project tests`.
- The exe is not code-signed yet, so Windows SmartScreen may warn on first run.

## Repository layout
- `source/`: the app. `tests/`: dependency-free test runner. `docs/`: testing notes. `assets/`: icon and screenshots.
- `shared/`: the window, theme and button code that every NeatExe tool compiles into its exe (an identical copy is in each tool's repository).

## More free Windows tools
Part of **[NeatExe](https://neatexe.com)**, a collection of free, portable Windows tools. See the [full list of tools](https://github.com/tt3214/windows-utility-hub), each open source with checksummed releases.

Tool page with download and checksum: https://neatexe.com/tools/uuid-generator

## Licence
[MIT](LICENSE).
