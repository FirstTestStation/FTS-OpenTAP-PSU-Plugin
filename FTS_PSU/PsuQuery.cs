using OpenTap;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace FTS_PSU
{
    [Display("PSU Query", Groups: new[] { "FTS_PSU"},
        Description: "Sends a SCPI query to the PSU and returns the response. " +
                     "Optionally validates that the response contains an expected substring.")]
    public class PsuQry : BasePsuTestStep
    {
        #region Properties

        [Display("PSU", Group: "Resources", Order: 1)]
        public GenericPsu Psu { get; set; }

        [Display("Predefined Query", Group: "Command", Order: 2.1,
            Description: "Select a predefined query. Auto-fills the SCPI Query field.")]
        [AvailableValues(nameof(AvailableQueries))]
        public string SelectedQuery
        {
            get => _selectedQuery;
            set { _selectedQuery = value; SyncQueryFromSelection(); }
        }
        private string _selectedQuery = "";

        [Display("SCPI Query", Group: "Command", Order: 2.2,
            Description: "The SCPI query to send.")]
        public string ScpiQuery { get; set; } = "";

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
                var qrys = PsuScpiRepository.GetDefinition(Psu?.Model)?.Queries;
                if (qrys != null) list.AddRange(qrys.Select(q => $"{q.ScpiValue} — {q.Description}"));
                return list;
            }
        }
        #endregion

        #region Run
        public override void Run()
        {
            if (Psu == null) throw new ArgumentNullException("PSU instrument not assigned.");

            string query = ScpiQuery?.Trim();
            if (string.IsNullOrWhiteSpace(query))
            {
                Log.Warning("No query specified. Step skipped.");
                UpgradeVerdict(Verdict.Pass);
                return;
            }

            Response = Psu.ExecuteCommand(query, expectQuery: true) ?? "";
            Log.Info($"Query: {query} -> '{Response}'");

            if (CheckResponse)
            {
                bool match  = Response.Contains(Expected.Trim(), StringComparison.OrdinalIgnoreCase);
                Verdict v   = match ? Verdict.Pass : Verdict.Fail;
                UpgradeVerdict(v);
                PublishString(query, Response, Expected, "", v);
            }
            else
            {
                UpgradeVerdict(Verdict.Pass);
            }
        }
        #endregion

        private void SyncQueryFromSelection()
        {
            if (string.IsNullOrWhiteSpace(_selectedQuery)) return;
            string scpi = _selectedQuery.Contains(" — ")
                ? _selectedQuery.Split(new[] { " — " }, StringSplitOptions.None)[0].Trim()
                : _selectedQuery.Trim();
            ScpiQuery = scpi;
        }
    }
}
