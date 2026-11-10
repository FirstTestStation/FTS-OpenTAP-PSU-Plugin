using System.Collections.Generic;
using System.Xml.Serialization;

namespace FTS_PSU
{
    // ── Top-level PSU definition (one per XML file / model) ──────────────────
    public class PsuDefinition
    {
        public string Model { get; set; }
        public PsuCommSettings   CommSettings   { get; set; } = new PsuCommSettings();
        public PsuCommonCommands CommonCommands { get; set; } = new PsuCommonCommands();
        public List<PsuChannel>  Channels       { get; set; } = new List<PsuChannel>();
        public List<PsuXmlItem>  Commands       { get; set; } = new List<PsuXmlItem>();
        public List<PsuParamCmd> CommandsWithParam { get; set; } = new List<PsuParamCmd>();
        public List<PsuXmlItem>  Queries        { get; set; } = new List<PsuXmlItem>();
    }

    // ── Re-usable key/value item (for dropdown lists in UI) ──────────────────
    public class PsuXmlItem
    {
        public string Name        { get; set; }
        public string Alias       { get; set; }   // standard name stored in the TapPlan (defaults to Name)
        public string ScpiValue   { get; set; }
        public string Description { get; set; }
    }

    // ── Parameterized command (e.g. VOLT {Value}, CURR {Value}) ──────────────
    public class PsuParamCmd
    {
        public string Name        { get; set; }
        public string Alias       { get; set; }   // standard name stored in the TapPlan (defaults to Name)
        public string Scpi        { get; set; }
        public string Description { get; set; }
        public string ParamLabel  { get; set; }
        public string ParamLabel2 { get; set; }
        public bool HasTwoParams  =>
            !string.IsNullOrEmpty(Scpi) && Scpi.Contains("{Value2}");
    }

    // ── Channel descriptor loaded from XML ───────────────────────────────────
    public class PsuChannel
    {
        public string Name       { get; set; }   // e.g. "CH1", "P6V", "P25V"
        public string Alias      { get; set; }   // standard name stored in the TapPlan, e.g. "CH1" (defaults to Name)
        public string ScpiValue  { get; set; }   // e.g. "1", "P6V"
        public double VoltMin    { get; set; }
        public double VoltMax    { get; set; }
        public double CurrMin    { get; set; }
        public double CurrMax    { get; set; }
        public string Description { get; set; }
    }

    // ── Voltage range descriptor (e.g. P8V, P50V) ────────────────────────────
    public class PsuRange
    {
        public string Name { get; set; }   // Display name:  "P8V", "P50V"
        public string Alias { get; set; }  // standard name stored in the TapPlan, e.g. "Low" (defaults to Name)
        public string ScpiValue { get; set; }   // Sent to SCPI:  "P8V", "P50V"
        public double VoltMax { get; set; }   // Validation:     8.0,  50.0
    }




    // ── Communication settings ────────────────────────────────────────────────
    public class PsuCommSettings
    {
        public bool   UseOpcSync           { get; set; }
        public string SuccessPrompt        { get; set; }
        public string CommandErrorPrompt   { get; set; }
        public string ExecutionErrorPrompt { get; set; }
    }

    // ── All SCPI command/query strings for a model ────────────────────────────
    public class PsuCommonCommands
    {
        // ── IEEE 488.2 common ─────────────────────────────────────────────────
        public string RemoteCommand { get; set; }
        public string LocalCommand  { get; set; }

        // ── Output enable / disable ───────────────────────────────────────────
        // Single-output PSU: OUTP ON / OUTP OFF
        // Multi-output PSU:  OUTP {Channel},ON  (use {Channel} placeholder)
        public string OutputOnCommand  { get; set; }
        public string OutputOffCommand { get; set; }
        public string OutputQuery      { get; set; }
        public string OutputOn         { get; set; }   // expected query response "1" or "ON"
        public string OutputOff        { get; set; }

        // ── Channel selection (multi-output only) ─────────────────────────────
        // e.g. "INST:SEL {Channel}"  — leave empty for single-output models
        public string ChannelSelectCommand { get; set; }
        public string ChannelSelectQuery   { get; set; }

        // ── Voltage ───────────────────────────────────────────────────────────
        public string VoltageCommand { get; set; }   // VOLT {Value}  or  APPL {Channel},{Value}
        public string VoltageQuery   { get; set; }   // VOLT?  or  VOLT:MEAS?

        // ── Current ───────────────────────────────────────────────────────────
        public string CurrentCommand { get; set; }   // CURR {Value}
        public string CurrentQuery   { get; set; }   // CURR?

        // ── Voltage range (if supported) ───────────────────────────────────────
        public string VoltageRangeCommand { get; set; }  // e.g. "VOLT:RANG {Value}"
        public string VoltageRangeQuery { get; set; }    // e.g. "VOLT:RANG?"
        public List<PsuRange> VoltageRanges { get; set; } = new List<PsuRange>(); // ← ADD THIS


        // ── Measure (read actual output) ──────────────────────────────────────
        public string MeasVoltageQuery { get; set; }  // MEAS:VOLT?  or  MEAS:SCAL:VOLT:DC?
        public string MeasCurrentQuery { get; set; }  // MEAS:CURR?

        // ── OVP / OCP protection ──────────────────────────────────────────────
        public string OvpLevelCommand { get; set; }   // VOLT:PROT {Value}
        public string OvpLevelQuery   { get; set; }   // VOLT:PROT?
        public string OvpStateOnCmd   { get; set; }   // VOLT:PROT:STAT ON
        public string OvpStateOffCmd  { get; set; }
        public string OvpStateQuery   { get; set; }
        public string OcpStateOnCmd   { get; set; }   // CURR:PROT:STAT ON
        public string OcpStateOffCmd  { get; set; }
        public string OcpStateQuery   { get; set; }
        public string OcpLevelCommand { get; set; }   // CURR:PROT:LEV {Value}
        public string OcpLevelQuery   { get; set; }

        // ── Tracking / combining (E3631 specific) ────────────────────────────
        // e.g. "OUTP:TRACK {Value}"  — leave empty if not supported
        public string TrackingCommand { get; set; }
        public string TrackingQuery   { get; set; }

        // ── System / error ────────────────────────────────────────────────────
        public string SystemErrorQuery { get; set; }  // SYST:ERR?

        // ── Tolerance for numeric validation ─────────────────────────────────
        public double ValidationTolerance { get; set; } = 0.01;
    }
}
