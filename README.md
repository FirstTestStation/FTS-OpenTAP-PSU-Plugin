# FTS_PSU

An [OpenTAP](https://www.opentap.io/) plugin providing test steps and instrument definitions for SCPI Power Supply Units. Designed for automated power delivery, voltage/current configuration, and production test plans. The open-source code has been built for versatility — it is not tied to any specific PSU model. Instead, a lightweight XML file, one per instrument model, defines all SCPI commands accepted by that power supply. Adding a brand-new instrument requires no C# code changes and no edits to any repository: drop in a new XML file and the plugin adapts automatically. This makes FTS_PSU equally at home driving a bench-top lab supply during development or a rack-mounted production PSU on a manufacturing floor.

---

## Supported Instruments

| Model | Interface | Voltage Ranges |
|---|---|---|
| Keysight / Agilent E3644A | GPIB / RS-232 | P8V, P20V |

Adding support for a new model requires only a new XML file in `PsuModels/` — no C# code changes, no repository edits.

---

## Test Steps

| Step Name | Description |
|-----------|-------------|
| **PSU Command** | Sends a SCPI command to the PSU. Supports predefined commands, custom commands, and parameterized commands with one or two value placeholders. An optional query-back validation can verify the instrument accepted the command. |
| **PSU Measure** | Reads back voltage or current from the instrument and validates the value against Low and High limits. Result is published and verdict set accordingly. |
| **PSU Output Control** | Enables or disables the PSU output. Optionally queries the instrument to verify the output state. |
| **PSU Protection** | Configures Over-Voltage Protection (OVP) and Over-Current Protection (OCP) — state and level can be set independently. |
| **PSU Query** | Sends a SCPI query to the PSU and returns the raw response. Optionally validates that the response matches an expected value and sets the step verdict. |
| **PSU Set Output** | Switches the voltage range, sets the output voltage, and sets the current limit. Each of the three operations can be independently enabled or disabled. |

---

## Validation Test Plan

`E3644A_PSU_Validation.TapPlan` is included in the package. It exercises all plugin test steps against an E3644A and serves as both a post-install functional check and a practical usage reference. `Psu.TapSetting` is required to define the hardware used with the test plan.

```
1 - Instrument Identity
    1.1 - IDN Query                         *IDN? — verify response contains "E3644A"
    1.2 - RST Reset                         *RST — factory reset
    1.3 - CLS Clear Status                  *CLS — clear status registers
    1.4 - SYST ERR After Reset              SYST:ERR? — expect +0

2 - Output Control
    2.1 - Output OFF Baseline               Disable output, verify state
    2.2 - Output ON Verify                  Enable output, verify state
    2.3 - Output OFF Before Programming     Disable output before setting voltage

3 - P8V Range Tests
    3.1 - Set P8V / 5.0V / 4.0A            Range switch + voltage + current
    3.2 - Output ON                         Enable output, verify state
    3.3 - Settle 500ms
    3.4 - Measure Voltage 5.0V ±1%         Limits: 4.95 V – 5.05 V
    3.5 - Measure Current No-Load           Limits: 0 A – 0.5 A
    3.6 - Output OFF

4 - OVP Tests P8V
    4.1 - OVP Enable Level 7.0V            Enable OVP, set level to 7.0 V
    4.2 - OVP State ON Verify               VOLT:PROT:STAT? — expect 1
    4.3 - OVP Not Tripped                   VOLT:PROT:TRIP? — expect 0
    4.4 - OVP Disable                       Disable OVP
    4.5 - OVP Clear Latch                   VOLT:PROT:CLE

5 - P20V Range Tests
    5.1 - Set P20V / 15.0V / 2.0A          Range switch + voltage + current
    5.2 - OVP Enable Level 18.0V           Enable OVP, set level to 18.0 V
    5.3 - Output ON                         Enable output, verify state
    5.4 - Settle 500ms
    5.5 - Measure Voltage 15.0V ±1%        Limits: 14.85 V – 15.15 V
    5.6 - Measure Current No-Load           Limits: 0 A – 0.5 A
    5.7 - Output OFF

6 - Display Commands
    6.1 - Display ON                        DISP:STAT ON
    6.2 - Set Display Text Validate         DISP:TEXT "PSU TEST" — query-back verify
    6.3 - Display Text Clear                DISP:TEXT:CLE
    6.4 - Display OFF                       DISP:STAT OFF
    6.5 - Display ON Restore                DISP:STAT ON

7 - Status Registers and Self-Test
    7.1 - Condition Register Log            STAT:QUES:COND? — get CC or CV mode of Psu
    7.2 - ESR Expect 0                      *ESR? — expect 0
    7.3 - STB Log                           *STB? — log only
    7.4 - OPC Expect 1                      *OPC? — expect 1
    7.5 - Self-Test Expect 0                *TST? — expect 0
    7.6 - SYST ERR Final Check              SYST:ERR? — expect +0

8 - OVP Trip Verification
    8.1 - Set 5.0V (P8V range)             PsuSetOutput — 5.0 V / 1.0 A
    8.2 - Set OVP 3.0V                     OVP level below Vset to force trip
    8.3 - Output ON (expect OVP trip)       Enable output, no state verify
    8.4 - Settle 300ms
    8.5 - Verify OVP Tripped               VOLT:PROT:TRIP? — expect 1
    8.6 - Set OVP 7.0V                     Raise OVP above Vset to remove overvoltage
    8.7 - OVP Clear Latch                   VOLT:PROT:CLE
    8.8 - Verify Latch Cleared             VOLT:PROT:TRIP? — expect 0
    8.9 - Restore OVP 7.0V Safe Level

9 - Cleanup
    9.1 - Check Error                       SYST:ERR? — expect No error
    9.2 - Reset Safe State                  *RST
```

---

## Project Structure

```
FTS_PSU/
├── FTS_PSU.csproj
├── FTS_PSU.sln
├── package.xml
├── BasePsuTestStep.cs       — Abstract base class for all PSU test steps
├── GenericPsu.cs            — Instrument driver (ScpiInstrument)
├── ScpiHelper.cs            — SCPI communication utilities
├── PsuDataModels.cs         — Data model classes (PsuDefinition, PsuChannel, PsuVoltageRange, etc.)
├── PsuScpiRepository.cs     — Loads and exposes XML model definitions at runtime
├── PsuSetOutput.cs          — Select range, set voltage, set current limit
├── PsuOutputControl.cs      — Enable / disable output with optional verification
├── PsuMeasure.cs            — Read back voltage or current with limit check
├── PsuProtection.cs         — Configure OVP and OCP protection settings
├── PsuCommand.cs            — Send any SCPI command (predefined, custom, or parameterized)
├── PsuQuery.cs              — Send any SCPI query with optional response validation
├── PsuModels/
│   └── Keysight_E3644A.xml  — E3644A instrument definition
└── Validation/
    └── E3644A_PSU_Validation.TapPlan
    └── PSU.TapSettings
```

---

## Adding a New Instrument Model

1. Create a new XML file in `PsuModels/`.
2. Define `CommonCommands`, `Channels`, and `VoltageRanges` for the new model.
3. Add the file to `package.xml` under `<Files>`.

No C# code changes required.

---

## Plugin Modification

- If modifications are required, follow the instructions from the [OpenTAP SDK YouTube tutorial](https://www.youtube.com/watch?v=BXTiCLEXcwI&list=PLdeXOCgDt7jhuDA_tVp3joJG0cV3Lzvo2&index=1) to set up the necessary environment.
- Clone the plugin repository.
- Load the `.csproj` file from the GitHub repository.

## License

This project is licensed under the [Mozilla Public License 2.0](https://www.mozilla.org/MPL/2.0/).

## Support

For support and questions, please open an issue on the GitHub repository or contact the maintainers.
