using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace FTS_PSU
{
    [Display("PSU Command", Groups: new[] { "FTS_PSU", },
        Description: "Sends a SCPI command to the PSU. Select from a predefined list, " +
                     "enter a custom command, or use a parameterized command with value placeholders.")]
    public class PsuCmd : BasePsuTestStep
    {
        #region Properties

        [Display("PSU", Group: "Resources", Order: 1)]
        public GenericPsu Psu { get; set; }

        // ── Fixed command ─────────────────────────────────────────────────────
        [Display("Command", Group: "Command", Order: 2.1,
            Description: "Select a predefined command from the instrument XML definition.")]
        [AvailableValues(nameof(AvailableCommands))]
        public string SelectedCommand
        {
            get => _selectedCommand;
            set { _selectedCommand = value; SyncScpiFromSelection(); }
        }
        private string _selectedCommand = "";

        [Display("SCPI Command", Group: "Command", Order: 2.2,
            Description: "The SCPI command to send. Auto-filled from predefined selection, or enter a custom command.")]
        public string ScpiCommand { get; set; } = "";

        // ── Parameterized command ─────────────────────────────────────────────
        [Display("Command w/ Parameter", Group: "Command w/ Parameter", Order: 3.1)]
        [AvailableValues(nameof(AvailableParamCommands))]
        public string SelectedParamCommand
        {
            get => _selectedParamCommand;
            set { _selectedParamCommand = value; SyncParamCommandFromSelection(); }
        }
        private string _selectedParamCommand = "";

        [Display("SCPI Template", Group: "Command w/ Parameter", Order: 3.2)]
        public string ScpiParamTemplate { get; set; } = "";

        [EnabledIf(nameof(HasParamCommand), true, HideIfDisabled = true)]
        [Display("Parameter Value", Group: "Command w/ Parameter", Order: 3.3)]
        public string ParameterValue { get; set; } = "";

        [EnabledIf(nameof(HasTwoParams), true, HideIfDisabled = true)]
        [Display("Parameter Value 2", Group: "Command w/ Parameter", Order: 3.4)]
        public string ParameterValue2 { get; set; } = "";

        // ── Validation ────────────────────────────────────────────────────────
        [Display("Validate?", Group: "Validation", Order: 4.1,
            Description: "Send a query after the command to verify the instrument accepted it.")]
        public bool Validate { get; set; } = false;

        [EnabledIf(nameof(Validate), true)]
        [Display("Validation Query", Group: "Validation", Order: 4.2)]
        public string ValidationQuery { get; set; } = "";

        [EnabledIf(nameof(Validate), true)]
        [Display("Expected Response", Group: "Validation", Order: 4.3)]
        public string ExpectedResponse { get; set; } = "";

        #endregion

        #region Available values
        [Browsable(false)]
        public IEnumerable<string> AvailableCommands
        {
            get
            {
                var list = new List<string> { "" };
                var cmds = PsuScpiRepository.GetDefinition(Psu?.Model)?.Commands;
                if (cmds != null) list.AddRange(cmds.Select(c => $"{c.ScpiValue} — {c.Description}"));
                return list;
            }
        }

        [Browsable(false)]
        public IEnumerable<string> AvailableParamCommands
        {
            get
            {
                var list = new List<string> { "" };
                var cmds = PsuScpiRepository.GetDefinition(Psu?.Model)?.CommandsWithParam;
                if (cmds != null) list.AddRange(cmds.Select(c => $"{c.Name} — {c.Description}"));
                return list;
            }
        }

        [Browsable(false)] public bool HasParamCommand => !string.IsNullOrWhiteSpace(ScpiParamTemplate);
        [Browsable(false)] public bool HasTwoParams    => HasParamCommand && ScpiParamTemplate.Contains("{Value2}");
        #endregion

        #region Run
        public override void Run()
        {
            if (Psu == null) throw new ArgumentNullException("PSU instrument not assigned.");

            string commandToSend = BuildCommand();
            if (string.IsNullOrWhiteSpace(commandToSend))
            {
                Log.Warning("No command specified. Step skipped.");
                UpgradeVerdict(Verdict.Pass);
                return;
            }

            Log.Info($"Sending: {commandToSend}");

            if (Validate)
            {
                Psu.ExecuteCommand(commandToSend, expectQuery: false);
                string actual = (Psu.ExecuteCommand(ValidationQuery, expectQuery: true) ?? "").Trim();
                double tol    = PsuScpiRepository.GetDefinition(Psu.Model)?.CommonCommands.ValidationTolerance ?? 0.01;
                bool   match  = ValuesMatch(ExpectedResponse, actual, tol);
                Verdict v     = match ? Verdict.Pass : Verdict.Fail;
                UpgradeVerdict(v);

                if (match)
                    Log.Info($"VERDICT PASS: '{ValidationQuery}' returned '{actual}'");
                else
                    Log.Error($"VERDICT FAIL: '{ValidationQuery}' returned '{actual}', expected '{ExpectedResponse}'");

                PublishString(commandToSend, actual, ExpectedResponse, "strcmp", v);
            }
            else
            {
                Psu.ExecuteCommand(commandToSend, expectQuery: false);
                UpgradeVerdict(Verdict.Pass);
            }
        }

        private string BuildCommand()
        {
            // Parameterized command takes priority
            if (!string.IsNullOrWhiteSpace(ScpiParamTemplate))
            {
                return ScpiParamTemplate
                    .Replace("{Value}",  ParameterValue  ?? "")
                    .Replace("{Value1}", ParameterValue  ?? "")
                    .Replace("{Value2}", ParameterValue2 ?? "");
            }
            return ScpiCommand?.Trim() ?? "";
        }

        private bool ValuesMatch(string expected, string actual, double tolerance)
        {
            string expStr = (expected ?? "").Trim().ToUpper();
            string actStr = (actual   ?? "").Trim().ToUpper();
            if (string.IsNullOrWhiteSpace(expStr) || string.IsNullOrWhiteSpace(actStr))
                return string.Equals(expStr, actStr, StringComparison.OrdinalIgnoreCase);
            bool isExpNum = double.TryParse(expStr, System.Globalization.NumberStyles.Any,
                                            System.Globalization.CultureInfo.InvariantCulture, out double expVal);
            bool isActNum = double.TryParse(actStr, System.Globalization.NumberStyles.Any,
                                            System.Globalization.CultureInfo.InvariantCulture, out double actVal);
            if (!isExpNum && expStr == "INF") { expVal = 9.9e37; isExpNum = true; }
            if (isExpNum && isActNum)
            {
                if (expVal >= 9.9e37 && actVal >= 9.9e37) return true;
                double delta = Math.Abs(expVal) > 1e-10 ? Math.Abs(expVal) * tolerance : tolerance;
                return Math.Abs(expVal - actVal) <= delta;
            }
            return string.Equals(expStr, actStr, StringComparison.OrdinalIgnoreCase);
        }
        #endregion

        #region Sync helpers
        private void SyncScpiFromSelection()
        {
            if (string.IsNullOrWhiteSpace(_selectedCommand)) return;
            string scpi = _selectedCommand.Contains(" — ")
                ? _selectedCommand.Split(new[] { " — " }, StringSplitOptions.None)[0].Trim()
                : _selectedCommand.Trim();
            ScpiCommand = scpi;
        }

        private void SyncParamCommandFromSelection()
        {
            if (string.IsNullOrWhiteSpace(_selectedParamCommand)) return;
            string label = _selectedParamCommand.Contains(" — ")
                ? _selectedParamCommand.Split(new[] { " — " }, StringSplitOptions.None)[0].Trim()
                : _selectedParamCommand.Trim();
            var match = PsuScpiRepository.GetDefinition(Psu?.Model)?.CommandsWithParam
                            .FirstOrDefault(c => c.Name == label);
            if (match != null) ScpiParamTemplate = match.Scpi;
        }
        #endregion
    }
}
