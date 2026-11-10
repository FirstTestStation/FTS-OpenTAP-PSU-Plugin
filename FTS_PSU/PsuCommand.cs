using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Xml.Serialization;

namespace FTS_PSU
{
    [Display("PSU Command", Groups: new[] { "FTS_PSU", },
        Description: "Sends a SCPI command to the PSU. Select from a predefined list (stored as a PSU-independent alias in the TapPlan), " +
                     "enter a custom command, or use a parameterized command with value placeholders.")]
    public class PsuCmd : BasePsuTestStep
    {
        #region Properties

        [Display("PSU", Group: "Resources", Order: 1)]
        public override GenericPsu Psu { get; set; }

        // ── Stored in the TapPlan: PSU-independent ALIASES (hidden) ─────────────
        [Browsable(false)] public string CommandAlias { get; set; } = "";
        [Browsable(false)] public string ParamCommandAlias { get; set; } = "";
        [Browsable(false)] public string QueryAlias { get; set; } = "";

        // ── Fixed command ─────────────────────────────────────────────────────
        [Display("Command", Group: "Command", Order: 2.1,
            Description: "Select a predefined command of the selected PSU. Only its alias is saved in the TapPlan.")]
        [AvailableValues(nameof(AvailableCommands))]
        [Browsable(true)] // XmlIgnore hides a setting from the editor unless Browsable(true) is explicit
        [XmlIgnore]
        public string SelectedCommand
        {
            get
            {
                var c = PsuScpiRepository.FindCommand(GetDef(), CommandAlias);
                return c != null ? PsuScpiRepository.CommandLabel(c) : CommandAlias;
            }
            set => CommandAlias = PsuScpiRepository.ToAlias(GetDef()?.Commands, PsuScpiRepository.CommandLabel, c => c.Alias, value);
        }

        [Display("Custom SCPI Command", Group: "Command", Order: 2.2,
            Description: "Raw SCPI sent as-is (NOT portable between PSUs). Used only when no predefined command is selected.")]
        [EnabledIf(nameof(NoAliasSelected), true)]
        public string ScpiCommand { get; set; } = "";

        [Display("Actual SCPI", Group: "Command", Order: 2.3,
            Description: "SCPI that will really be sent to the selected PSU (read-only). {Channel} is already replaced.")]
        [Browsable(true)]
        [XmlIgnore]
        public string ActualScpi
        {
            get
            {
                if (Psu == null) return "";
                return ResolveCommand(out string cmd, out string error) ? WithChannel(cmd) : error;
            }
        }

        // ── Parameterized command ─────────────────────────────────────────────
        [Display("Command w/ Parameter", Group: "Command w/ Parameter", Order: 3.1,
            Description: "Select a parameterized command — value field(s) will appear below.")]
        [AvailableValues(nameof(AvailableParamCommands))]
        [Browsable(true)]
        [XmlIgnore]
        public string SelectedParamCommand
        {
            get
            {
                var c = PsuScpiRepository.FindParamCommand(GetDef(), ParamCommandAlias);
                return c != null ? PsuScpiRepository.ParamCommandLabel(c) : ParamCommandAlias;
            }
            set => ParamCommandAlias = PsuScpiRepository.ToAlias(GetDef()?.CommandsWithParam, PsuScpiRepository.ParamCommandLabel, c => c.Alias, value);
        }

        // Read-only: resolved from the PSU definition, never stored in the TapPlan
        [Display("SCPI Template", Group: "Command w/ Parameter", Order: 3.2,
            Description: "SCPI template of the selected PSU (read-only). Placeholders are replaced by the values below.")]
        [Browsable(true)]
        [XmlIgnore]
        public string ScpiParamTemplate =>
            PsuScpiRepository.FindParamCommand(GetDef(), ParamCommandAlias)?.Scpi ?? "";

        [EnabledIf(nameof(HasParamCommand), true, HideIfDisabled = true)]
        [Display("Parameter Value", Group: "Command w/ Parameter", Order: 3.3,
            Description: "Value substituted into the {Value} or {Value1} placeholder.")]
        public string ParameterValue { get; set; } = "";

        [EnabledIf(nameof(HasTwoParams), true, HideIfDisabled = true)]
        [Display("Parameter Value 2", Group: "Command w/ Parameter", Order: 3.4,
            Description: "Value substituted into the {Value2} placeholder (only for two-parameter commands).")]
        public string ParameterValue2 { get; set; } = "";

        // ── Validation ────────────────────────────────────────────────────────
        [Display("Validate?", Group: "Validation", Order: 4.1,
            Description: "Send a query after the command to verify the instrument accepted it.")]
        public bool Validate { get; set; } = false;

        [EnabledIf(nameof(Validate), true)]
        [Display("Predefined Query", Group: "Validation", Order: 4.2,
            Description: "Select a predefined query of the selected PSU. Only its alias is saved in the TapPlan.")]
        [AvailableValues(nameof(AvailableQueries))]
        [Browsable(true)]
        [XmlIgnore]
        public string SelectedQuery
        {
            get
            {
                var q = PsuScpiRepository.FindQuery(GetDef(), QueryAlias);
                return q != null ? PsuScpiRepository.QueryLabel(q) : QueryAlias;
            }
            set => QueryAlias = PsuScpiRepository.ToAlias(GetDef()?.Queries, PsuScpiRepository.QueryLabel, q => q.Alias, value);
        }

        [EnabledIf(nameof(CanEditCustomQuery), true)]
        [Display("Custom Validation Query", Group: "Validation", Order: 4.3,
            Description: "Raw SCPI query (NOT portable between PSUs). Used only when no predefined query is selected.")]
        public string ValidationQuery { get; set; } = "";

        [EnabledIf(nameof(Validate), true)]
        [Display("Expected Response", Group: "Validation", Order: 4.4,
            Description: "Expected string returned by the validation query. Step verdict set to Pass or Fail.")]
        public string ExpectedResponse { get; set; } = "";

        #endregion

        #region Available value lists (labels of the selected PSU)
        [Browsable(false)]
        public IEnumerable<string> AvailableCommands
        {
            get
            {
                var list = new List<string> { "" };
                var cmds = GetDef()?.Commands;
                if (cmds != null) list.AddRange(cmds.Select(PsuScpiRepository.CommandLabel));
                return list.Distinct();
            }
        }

        [Browsable(false)]
        public IEnumerable<string> AvailableParamCommands
        {
            get
            {
                var list = new List<string> { "" };
                var cmds = GetDef()?.CommandsWithParam;
                if (cmds != null) list.AddRange(cmds.Select(PsuScpiRepository.ParamCommandLabel));
                return list.Distinct();
            }
        }

        [Browsable(false)]
        public IEnumerable<string> AvailableQueries
        {
            get
            {
                var list = new List<string> { "" };
                var queries = GetDef()?.Queries;
                if (queries != null) list.AddRange(queries.Select(PsuScpiRepository.QueryLabel));
                return list.Distinct();
            }
        }

        [Browsable(false)] public bool NoAliasSelected =>
            string.IsNullOrWhiteSpace(CommandAlias) && string.IsNullOrWhiteSpace(ParamCommandAlias);
        [Browsable(false)] public bool CanEditCustomQuery => Validate && string.IsNullOrWhiteSpace(QueryAlias);
        [Browsable(false)] public bool HasParamCommand => !string.IsNullOrWhiteSpace(ScpiParamTemplate);
        [Browsable(false)] public bool HasTwoParams => HasParamCommand && ScpiParamTemplate.Contains("{Value2}");
        #endregion

        #region Run
        public override void Run()
        {
            if (Psu == null) throw new ArgumentNullException("PSU instrument not assigned.");
            if (!CheckChannel()) return;

            // Resolve everything BEFORE sending, so an incompatible TapPlan sends nothing.
            if (!ResolveCommand(out string commandToSend, out string error))
            {
                Log.Error(error);
                UpgradeVerdict(Verdict.Fail);
                return;
            }

            string validationQuery = "";
            if (Validate && !ResolveQuery(out validationQuery, out error))
            {
                Log.Error(error);
                UpgradeVerdict(Verdict.Fail);
                return;
            }

            if (string.IsNullOrWhiteSpace(commandToSend) && !Validate)
            {
                Log.Warning("No command specified and Validation is disabled. Step skipped.");
                UpgradeVerdict(Verdict.Pass);
                return;
            }

            // Select the channel on multi-output models (only when a channel is chosen in the step)
            PrepareChannel();

            // 1. Send the command if one is provided
            if (!string.IsNullOrWhiteSpace(commandToSend))
            {
                Log.Info($"Sending: {WithChannel(commandToSend)}");
                Exec(commandToSend, expectQuery: false);
            }

            // 2. Perform Validation
            if (Validate)
            {
                if (string.IsNullOrWhiteSpace(validationQuery))
                {
                    Log.Error("Validation enabled but no Validation Query specified.");
                    UpgradeVerdict(Verdict.Error);
                    return;
                }

                string actual = (Exec(validationQuery, expectQuery: true) ?? "").Trim();

                double tol = PsuScpiRepository.GetDefinition(Psu.Model)?.CommonCommands.ValidationTolerance ?? 0.01;
                bool match = ScpiHelper.ValuesMatch(ExpectedResponse, actual, tol);
                Verdict v = match ? Verdict.Pass : Verdict.Fail;
                UpgradeVerdict(v);

                if (match)
                    Log.Info($"VERDICT PASS: '{validationQuery}' returned '{actual}'");
                else
                    Log.Error($"VERDICT FAIL: '{validationQuery}' returned '{actual}', expected '{ExpectedResponse}'");

                // Alias in the result file so results are identical whatever the PSU
                string resultName = !string.IsNullOrWhiteSpace(ParamCommandAlias) ? ParamCommandAlias
                                  : !string.IsNullOrWhiteSpace(CommandAlias) ? CommandAlias
                                  : string.IsNullOrWhiteSpace(commandToSend) ? "QueryOnly" : commandToSend;
                PublishString(resultName, actual, ExpectedResponse, "strcmp", v);
            }
            else
            {
                UpgradeVerdict(Verdict.Pass);
            }
        }
        #endregion

        #region Private helpers

        // Parameterized alias > fixed alias > custom SCPI
        private bool ResolveCommand(out string command, out string error)
        {
            command = ""; error = null;
            var def = GetDef();

            if (!string.IsNullOrWhiteSpace(ParamCommandAlias))
            {
                var pc = PsuScpiRepository.FindParamCommand(def, ParamCommandAlias);
                if (pc == null)
                {
                    error = $"Command alias '{ParamCommandAlias}' is not available on {Psu?.Model}.";
                    return false;
                }
                command = pc.Scpi
                    .Replace("{Value1}", ParameterValue?.Trim() ?? "")
                    .Replace("{Value2}", ParameterValue2?.Trim() ?? "")
                    .Replace("{Value}", ParameterValue?.Trim() ?? "")
                    .Trim();
                return true;
            }

            if (!string.IsNullOrWhiteSpace(CommandAlias))
            {
                var c = PsuScpiRepository.FindCommand(def, CommandAlias);
                if (c == null)
                {
                    error = $"Command alias '{CommandAlias}' is not available on {Psu?.Model}.";
                    return false;
                }
                command = c.ScpiValue?.Trim() ?? "";
                return true;
            }

            command = ScpiCommand?.Trim() ?? "";
            return true;
        }

        // Query alias > custom query
        private bool ResolveQuery(out string query, out string error)
        {
            query = ValidationQuery?.Trim() ?? ""; error = null;
            if (string.IsNullOrWhiteSpace(QueryAlias)) return true;

            var q = PsuScpiRepository.FindQuery(GetDef(), QueryAlias);
            if (q == null)
            {
                error = $"Query alias '{QueryAlias}' is not available on {Psu?.Model}.";
                return false;
            }
            query = q.ScpiValue?.Trim() ?? "";
            return true;
        }
        #endregion
    }
}
