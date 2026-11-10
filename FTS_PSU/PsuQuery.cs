using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Xml.Serialization;

namespace FTS_PSU
{
    [Display("PSU Query", Groups: new[] { "FTS_PSU"},
        Description: "Sends a SCPI query to the PSU and returns the response. " +
                     "Optionally validates that the response contains an expected substring.")]
    public class PsuQry : BasePsuTestStep
    {
        #region Properties

        [Display("PSU", Group: "Resources", Order: 1)]
        public override GenericPsu Psu { get; set; }

        // Stored in the TapPlan: PSU-independent alias (hidden)
        [Browsable(false)]
        public string QueryAlias { get; set; } = "";

        [Display("Predefined Query", Group: "Command", Order: 2.1,
            Description: "Select a predefined query of the selected PSU. Only its alias is saved in the TapPlan.")]
        [AvailableValues(nameof(AvailableQueries))]
        [Browsable(true)] // XmlIgnore hides a setting from the editor unless Browsable(true) is explicit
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

        [Display("Custom SCPI Query", Group: "Command", Order: 2.2,
            Description: "Raw SCPI query (NOT portable between PSUs). Used only when no predefined query is selected.")]
        [EnabledIf(nameof(NoAliasSelected), true)]
        public string ScpiQuery { get; set; } = "";

        [Display("Actual SCPI", Group: "Command", Order: 2.3,
            Description: "SCPI that will really be sent to the selected PSU (read-only). {Channel} is already replaced.")]
        [Browsable(true)]
        [XmlIgnore]
        public string ActualScpi
        {
            get
            {
                if (Psu == null) return "";
                return ResolveQuery(out string query, out string error) ? WithChannel(query) : error;
            }
        }

        [Display("Check Response?", Group: "Verdict Logic", Order: 3.1,
            Description: "Enable to compare the response against an expected substring.")]
        public bool CheckResponse { get; set; } = false;

        [EnabledIf(nameof(CheckResponse), true)]
        [Display("Expected Substring", Group: "Verdict Logic", Order: 3.2,
            Description: "Validation passes if this string is found anywhere in the response.")]
        public string Expected { get; set; } = "";

        [Output]
        [Display("Response Output", Group: "Output", Order: 4.1,
            Description: "The raw string returned by the PSU.")]
        public string Response { get; private set; } = "";

        #endregion

        #region Available values
        [Browsable(false)]
        public IEnumerable<string> AvailableQueries
        {
            get
            {
                var list = new List<string> { "" };
                var qrys = GetDef()?.Queries;
                if (qrys != null) list.AddRange(qrys.Select(PsuScpiRepository.QueryLabel));
                return list.Distinct();
            }
        }

        [Browsable(false)]
        public bool NoAliasSelected => string.IsNullOrWhiteSpace(QueryAlias);
        #endregion

        #region Run
        public override void Run()
        {
            if (Psu == null) throw new ArgumentNullException("PSU instrument not assigned.");
            if (!CheckChannel()) return;

            // Resolve alias -> SCPI of the PSU currently assigned
            if (!ResolveQuery(out string query, out string error))
            {
                Log.Error(error);
                UpgradeVerdict(Verdict.Fail);
                return;
            }

            if (string.IsNullOrWhiteSpace(query))
            {
                Log.Warning("No query specified. Step skipped.");
                UpgradeVerdict(Verdict.Pass);
                return;
            }

            // Select the channel on multi-output models (only when a channel is chosen in the step)
            PrepareChannel();

            Response = Exec(query, expectQuery: true) ?? "";
            Log.Info($"Query: {WithChannel(query)} -> '{Response}'");

            if (CheckResponse)
            {
                bool match  = Response.Contains((Expected ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                Verdict v   = match ? Verdict.Pass : Verdict.Fail;
                UpgradeVerdict(v);

                // Alias in the result file so results are identical whatever the PSU
                PublishString(string.IsNullOrWhiteSpace(QueryAlias) ? query : QueryAlias, Response, Expected, "", v);
            }
            else
            {
                UpgradeVerdict(Verdict.Pass);
            }
        }
        #endregion

        #region Private helpers

        // Alias > custom query
        private bool ResolveQuery(out string query, out string error)
        {
            query = ScpiQuery?.Trim() ?? ""; error = null;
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
