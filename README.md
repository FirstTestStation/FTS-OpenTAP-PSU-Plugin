# FTS_PSU OpenTAP Plugin 800-1115-xxx

An [OpenTAP](https://www.opentap.io/) plugin providing test steps and instrument definitions for SCPI Power Supply Units. Designed for automated power delivery, voltage/current configuration, and production test plans.

The plugin is not tied to any specific PSU model: a lightweight XML file, one per instrument model, defines all the SCPI commands accepted by that power supply. Adding a new instrument requires no C# code changes and no repository edits.

---

## Supported Instruments

| Model | Interface | Voltage Ranges / Outputs | Validation status |
|---|---|---|---|
| Keysight / Agilent E3644A | GPIB / RS-232 | P8V, P20V | Verified |
| Rigol DP821 / DP821A | USB (USBTMC) / LAN / RS-232 / GPIB (depending on options) | 2 channels, no range selection: CH1 60 V / 1 A, CH2 8 V / 10 A | Simulated |
| Tektronix PWS4000 series (PWS4205, PWS4305, PWS4323, PWS4602, PWS4721) | USB (USBTMC) / GPIB (TEK-USB-488 adapter) | 1 output, no range selection: 20 V / 5 A, 30 V / 5 A, 32 V / 3 A, 60 V / 2.5 A, 72 V / 1.2 A | Simulated |

Adding support for a new model requires only a new XML definition file in `PsuModels/` — no C# code changes, no repository edits.

---

## Test Steps

The plugin exposes six test steps in the **FTS_PSU** group within the OpenTAP Editor. A typical sequence starts with **PSU Set Output** to select the range, voltage and current limit, followed by **PSU Output Control** to enable the output, and **PSU Measure** to read back and validate the result. On multi-channel models (Rigol DP821), every step also offers a **Channel** drop-down.

| Step Name | Description |
|-----------|-------------|
| **PSU Set Output** | Switches the voltage range, sets the output voltage, and sets the current limit. Each of the three operations can be independently enabled or disabled. |
| **PSU Output Control** | Enables or disables the PSU output. Optionally queries the instrument to verify the output state. |
| **PSU Measure** | Reads back voltage or current from the instrument and validates the value against Low and High limits. Result is published and verdict set accordingly. |
| **PSU Protection** | Configures Over-Voltage Protection (OVP) and Over-Current Protection (OCP) — state and level can be set independently. |
| **PSU Command** | Sends a SCPI command to the PSU. Supports predefined commands, custom commands, and parameterized commands with one or two value placeholders. An optional query-back validation can verify the instrument accepted the command. |
| **PSU Query** | Sends a SCPI query to the PSU and returns the raw response. Optionally validates that the response matches an expected value and sets the step verdict. |

> **Note:** OCP is not available on the Tektronix PWS4000 series. On this series, `VOLT:RANG` is a continuous Max Voltage limit and not a range selection.

### `PSU Command` — Input Modes

| Mode | How to use |
|---|---|
| **Predefined** | Select from dropdown — list populated from the XML definition |
| **Custom** | Type any SCPI string directly into the command field |
| **Parameterized** | Select a parameterized command — value fields appear for `{Value}` / `{Value1}` / `{Value2}` placeholders |

---

## Installation

To install the `FTS_PSU` plugin, two methods are available: download the TapPackage from the **Releases** section of this repository, or, if modifications are required, clone the repository and build it.

### Method 1: Download from Releases

1. **Download the Package**:
    - Go to the [Releases](https://github.com/FirstTestStation/FTS-OpenTAP-PSU-Plugin/releases) section of the repository.
    - Download the latest `FTS_PSU.<version>.TapPackage` file from the **Assets** list.

2. **Install the Package using the OpenTAP Package Manager**:
    - Launch the OpenTAP Package Manager.
    - Click on the **`+`** button to open the file explorer, navigate to the downloaded file, and select the **TapPackage** to install.
    - Once the installation is complete, close the Package Manager.

    Alternatively, install it from the command line:
    ```sh
    tap package install -f FTS_PSU.<version>.TapPackage
    ```

> **Note:** Only install packages from the **Releases** section for normal use. They are built from a tagged commit and carry a clean version number (for example `1.0.0`). Versions with a pre-release suffix (`-beta`, `-rc`, `-alpha`) are development builds.

### Method 2: Clone and Build

1. **Clone the Repository**:
    ```sh
    git clone https://github.com/FirstTestStation/FTS-OpenTAP-PSU-Plugin.git
    ```

2. **Choose the version to build**. The package version is computed by Git (see *Versioning*). To build a released version, check out its tag; otherwise you get a pre-release version of the current commit:
    ```sh
    cd FTS-OpenTAP-PSU-Plugin
    git checkout v1.0.0
    ```
    Do not use a shallow clone (`--depth`): the version calculation needs the commit history and the tags.

3. **Build and Pack** the project in Visual Studio (see the *Build* section).

4. **Install the Package using the OpenTAP Package Manager**:
    - Launch the OpenTAP Package Manager.
    - Click on the **`+`** button to open the file explorer, navigate to the cloned directory (`bin/release/*.TapPackage`), and select the **TapPackage** to install.
    - Once the installation is complete, close the Package Manager.

> **Note:** The validation TapPlans record the package version they were saved with (for example `^1.0.0`). A pre-release build such as `1.0.0-beta.N` does not satisfy this requirement, and the plans then fail to load with a version error. Build from a release tag to avoid it.

---

## Validation

The OpenTAP plugin test steps have been verified by running a validation TapPlan. No other instrument was required to perform the validation.

The validation of the test steps does not verify the functionality of the instrument; it only verifies that the test steps execute the commands and provide the expected answers.

The validation TapPlan must not be considered a selftest of the instrument. It exercises all plugin test steps and serves as both a post-install functional check and a practical usage reference.

The package ships the validation plans and the bench settings they need. They are installed under `Packages/FTS_PSU/Validation/`.

| File | Purpose | Status |
|---|---|---|
| `Keysight_E3644A_Validation__Verified_.TapPlan` | Validation plan for the Keysight E3644A (9 sequences, 56 steps) | Verified |
| `Rigol_DP821_Validation__Simulated_.TapPlan` | Validation plan for the Rigol DP821, both channels (13 sequences, 127 steps) | Simulated |
| `Tektronix_PWS4000_Validation_Simulated_.TapPlan` | Validation plan for the Tektronix PWS4000 series, valid for PWS4205 to PWS4721 (10 sequences, 70 steps) | Simulated |
| `PSU.TapSettings` | Bench settings: the `PSU` instrument entry (VISA alias `Psu`, model `E3644A`) that the plans reference | — |

### Validation status

Each validation plan and each supported instrument has one of three statuses:

| Status | Meaning |
|---|---|
| **Verified** | The validation TapPlan was run against the real instrument and every step ended with a **PASS** verdict. |
| **Simulated** | The validation TapPlan was run against a simulated instrument only ([FTS Simulator](https://github.com/FirstTestStation/FTS_Simulator)). Not yet run against the real instrument, and a **PASS** on each step is not guaranteed. |
| **Not Tested** | No validation TapPlan has been run for this instrument. |

The status is shown in the *Validation status* column of *Supported Instruments*, in the *Status* column above, and in the file name of each validation plan.

> **Note:** The Rigol DP821 and the Tektronix PWS4000 series have been validated against the FTS Simulator only. Their XML definitions (`Rigol_DP821.xml`, `Tektronix_PWS4000.xml`) have been developed from the manufacturer programming guides but have not yet been validated on the real instrument.

> **Note:** A physical or simulated PSU needs to be present to run the validation plan. With a simulated instrument, a **PASS** on each test step is not guaranteed.

### Preparation

Before running the validation plan, the instrument must be defined in **Keysight Connection Expert**:

1. Connect the PSU to the computer (GPIB or RS-232).
2. Open **Keysight Connection Expert** and check that the instrument is detected under *Devices and Interfaces*, with its communication settings matching the instrument configuration.
3. Define the alias **`Psu`** for the instrument address. This is the address name already selected in the imported `PSU.TapSettings`, so the plan works without any change in the instrument settings. In Keysight Connection Expert, the alias is set in the instrument properties as the VISA alias.
4. Test the communication with **Interactive IO**: send the `*IDN?` query and check that the instrument returns its identification string (it must contain the model name checked by the *Instrument Identity* sequence of the plan, for example `E3644A`).

> **Note:** To run a plan against the FTS Simulator, define the alias **`Psu`** on the virtual serial port of the simulated PSU instead of a physical address.

> **Note:** Connection Expert is used here as an example. Any other tool that can define the resource and test the communication can be used instead, such as NI-MAX or a Python script (for example with PyVISA).

If the instrument is not defined, or if its name differs from the one in the bench settings, the plugin cannot open the connection and the validation plan will fail on the first step. To use another name, select it in the instrument settings after the import (see below).

> **Warning:** The plan switches the output on at several voltages. Disconnect any load or device under test from the PSU output before running it.

### Using them

1. Import `PSU.TapSettings` from the Bench Settings window (*Settings → Bench*, **Import**), or recreate the instrument there.
2. In the instrument settings, check that the address matches the resource defined in Automation Explorer, or select the model of your own instrument (`E3644A` is preselected in the imported settings; the other models are `DP821A`, `DP821`, `PWS4205`, `PWS4305`, `PWS4323`, `PWS4602` and `PWS4721`) and its resource.
3. Load the validation plan in the OpenTAP Editor: select **File → Open** (or `Ctrl+O`), go to the `Packages/FTS_PSU/Validation/` folder of the OpenTAP installation, and open the plan matching your instrument, for example `Keysight_E3644A_Validation__Verified_.TapPlan`.
4. Check that each step shows the PSU instrument without a warning icon. If a step shows a warning, the instrument was not found in the bench settings (see step 1).
5. Click **Run** to start the plan and check that every step ends with a **PASS** verdict.

---

## XML Instrument Definition

Each instrument is described by one XML file in the `PsuModels/` folder. The driver loads it at runtime, so the instrument behaviour is **configurable without touching the C# code**: edit the XML, rebuild the package, and the change is available in the test steps.

An XML file can define:

- **Model:** the exact model name used to look up the command definitions.
- **Common commands:** the SCPI commands and queries shared by all channels (output state, voltage, current, protection, remote/local, and so on).
- **Channels:** the output channels of the power supply.
- **Voltage ranges:** the ranges offered in `PSU Set Output`, each with its SCPI command and its voltage and current limits.
- **Commands and queries:** any SCPI command or query of the instrument can be added to the XML. They then appear in the predefined lists of `PSU Command` and `PSU Query`, so new SCPI commands can be exposed without writing code.

Parameterized commands use the placeholders `{Value}`, `{Value1}` and `{Value2}` in their SCPI string. In `PSU Command`, one input field appears per placeholder.

---

## Build

### Prerequisites
- Visual Studio 2022 or later with the .NET 9 SDK (`net9.0-windows`)
- OpenTAP 9.x (restored automatically through the `OpenTAP` NuGet package)
- Git, with the full history and the tags of the repository (no shallow clone)

To set up the development environment, you can follow the [OpenTAP SDK YouTube tutorial](https://www.youtube.com/watch?v=BXTiCLEXcwI&list=PLdeXOCgDt7jhuDA_tVp3joJG0cV3Lzvo2&index=1).

### Versioning

The package version follows [semantic versioning](https://semver.org/) and is computed by OpenTAP's *Git assisted versioning*:

- `package.xml` uses `Version="$(GitVersion)"`, and the DLL receives the same version (`SetAssemblyInfo`).
- The `.gitversion` file at the root of the repository sets the first three numbers (`X.Y.Z`):
  ```
  version = 1.0.0
  ```
- The rest of the version comes from the Git history:

| Build from | Resulting version | Use |
|---|---|---|
| Commit with an **annotated tag** `vX.Y.Z` | `X.Y.Z` | Release |
| Branch `main` / `master` / `develop`, no tag | `X.Y.Z-beta.N+<hash>` | Development |
| Branch `release…`, no tag | `X.Y.Z-rc.M+<hash>` | Release candidate |
| Any other branch | `X.Y.Z-alpha.N.M+<hash>.<branch>` | Feature work |

Only **annotated** tags are recognized; lightweight tags are ignored.

To preview the version that will be generated, run `tap sdk gitversion` with the OpenTAP command line. `tap` is usually not on the `PATH`, so run it from the project output folder (the folder containing `tap.exe`, `FTS_PSU\bin\Release` after a build). In PowerShell, the current folder is not searched, so the command must start with `.\` (or `./`):

```powershell
cd FTS_PSU\bin\Release
.\tap sdk gitversion
```

Example of output for a commit without a release tag: `1.0.0-beta.1.1+56b2f910`. For a tagged commit the output is exactly `1.0.0`.

> **Note:** The command finds the Git repository from the current folder, so it works as long as the folder is inside the repository. If you run `tap` from another location (for example the OpenTAP installation folder), add `--dir "<repository folder>"`.

Choose the number in `.gitversion` according to the type of change:

| Change | Version increment |
|---|---|
| Bug fix | patch (`1.0.0` → `1.0.1`) |
| Backward-compatible addition (for example a new instrument XML) | minor (`1.1.0`) |
| Change that breaks existing TapPlans (for example renaming or removing an alias) | major (`2.0.0`) |

### Build and Pack (Visual Studio)

1. Clone the plugin repository and load the `.csproj` file in Visual Studio.
2. Check the version with `.\tap sdk gitversion`, run from `FTS_PSU\bin\Release` (see *Versioning*).
3. Set the configuration to **Release** (the package is only created in Release).
4. In Solution Explorer, right-click the project and select **Pack**.

This builds the plugin and produces `FTS_PSU.<version>.TapPackage` containing the DLL, the XML definition files (`PsuModels/`) and the validation files (`Validation/`: TapPlans and `PSU.TapSettings`).

### Releasing a new version

1. Update `version` in `.gitversion` for the new release (skip this step if the number is unchanged).
2. Commit all changes, including the updated validation plans.
3. Create and push an annotated tag:
   ```sh
   git tag -a v1.0.0 -m "version 1.0.0"
   git push origin v1.0.0
   ```
4. Check that `.\tap sdk gitversion` returns exactly `1.0.0`, then build in **Release** and pack.
5. Install the resulting package, open and save the validation TapPlans once so that they record the released version, and run them.
6. Attach `FTS_PSU.1.0.0.TapPackage` to a GitHub release (and publish it to the OpenTAP package repository).

> **Warning:** Never move or reuse a tag after a package has been published. Fix the problem in a new patch version instead.

---

## Adding a New Instrument Model

1. Create a new XML file in `PsuModels/`.
2. Define `CommonCommands`, `Channels`, and `VoltageRanges` for the new model.
3. Add the file to `package.xml` under `<Files>` if it is not already covered by a wildcard.
4. Optionally add a validation plan in `Validation/`, with its status (**Verified** or **Simulated**) in the file name.

No C# code changes required.

---

## License

MIT License — see [`LICENSE`](LICENSE) for details.

## Support

For support and questions, please open an issue on the GitHub repository or contact the maintainers.