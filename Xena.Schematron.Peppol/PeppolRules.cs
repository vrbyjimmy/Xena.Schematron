using System.Xml.Linq;

namespace Xena.Schematron.Peppol;

/// <summary>
/// Every bundled rule set, and the rule set of a document: found from the specification identifier
/// (<c>cbc:CustomizationID</c>, or <c>ram:GuidelineSpecifiedDocumentContextParameter/ram:ID</c> of CII) and, where several
/// releases are bundled, from the day: the newest release mandatory on that day (the oldest one before any is).
/// </summary>
public static class PeppolRules
{
    private const string Cen = "urn:cen.eu:en16931:2017";
    private const string BillingId = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";
    private const string SelfBillingId = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:selfbilling:3.0";

    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private static readonly XNamespace Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private static readonly XNamespace Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Sbdh = "http://www.unece.org/cefact/namespaces/StandardBusinessDocumentHeader";
    private static readonly XNamespace UblInvoice = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private static readonly XNamespace UblCreditNote = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";

    /// <summary>Every bundled rule set.</summary>
    public static IReadOnlyList<PeppolRuleSet> All { get; } =
    [
        new("en16931-ubl-1.3.16", "EN 16931 (UBL)", PeppolArea.EN16931, "UBL", "1.3.16", null, ["en16931/1.3.16/CEN-EN16931-UBL.sch"], [Cen]),
        new("en16931-ubl-1.3.17", "EN 16931 (UBL)", PeppolArea.EN16931, "UBL", "1.3.17", null, ["en16931/1.3.17/CEN-EN16931-UBL.sch"], [Cen]),
        new("en16931-cii-1.3.16", "EN 16931 (CII)", PeppolArea.EN16931, "CII", "1.3.16", null, ["en16931/1.3.16/CEN-EN16931-CII.sch"], [Cen]),
        new("en16931-cii-1.3.17", "EN 16931 (CII)", PeppolArea.EN16931, "CII", "1.3.17", null, ["en16931/1.3.17/CEN-EN16931-CII.sch"], [Cen]),
        new("billing-3.0.22", "Peppol BIS Billing 3.0 (UBL)", PeppolArea.Billing, "UBL", "3.0.22", new DateOnly(2026, 8, 17), ["en16931/1.3.16/CEN-EN16931-UBL.sch", "billing/3.0.22/PEPPOL-EN16931-UBL.sch"], [BillingId]),
        new("billing-3.1.0", "Peppol BIS Billing 3.0 (UBL)", PeppolArea.Billing, "UBL", "3.1.0", new DateOnly(2027, 2, 22), ["billing/3.1.0/CEN-EN16931-UBL.sch", "billing/3.1.0/PEPPOL-EN16931-UBL.sch"], [BillingId]),
        new("self-billing-3.0.2", "Peppol BIS Self-Billing 3.0 (UBL)", PeppolArea.SelfBilling, "UBL", "3.0.2", new DateOnly(2026, 8, 17), ["en16931/1.3.16/CEN-EN16931-UBL.sch", "self-billing/3.0.2/PEPPOL-EN16931-UBL-SB.sch"], [SelfBillingId]),
        new("self-billing-3.1.0", "Peppol BIS Self-Billing 3.0 (UBL)", PeppolArea.SelfBilling, "UBL", "3.1.0", new DateOnly(2027, 2, 22), ["billing/3.1.0/CEN-EN16931-UBL.sch", "self-billing/3.1.0/PEPPOL-EN16931-UBL-SB.sch"], [SelfBillingId]),
        new("envelope-3.0.22", "Peppol Business Message Envelope (SBDH)", PeppolArea.Envelope, "SBDH", "3.0.22", new DateOnly(2026, 8, 17), ["billing/3.0.22/PeppolBIS-Envelope-Rules.sch"], []),
        new("envelope-3.1.0", "Peppol Business Message Envelope (SBDH)", PeppolArea.Envelope, "SBDH", "3.1.0", new DateOnly(2027, 2, 22), ["billing/3.1.0/PeppolBIS-Envelope-Rules.sch"], []),
        new("post-award-t01-3.0.17", "Peppol Order (T01)", PeppolArea.PostAward, "T01", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T01.sch"], ["urn:fdc:peppol.eu:poacc:trns:order:3"]),
        new("post-award-t16-3.0.17", "Peppol Despatch Advice (T16)", PeppolArea.PostAward, "T16", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T16.sch"], ["urn:fdc:peppol.eu:poacc:trns:despatch_advice:3"]),
        new("post-award-t19-3.0.17", "Peppol Catalogue (T19)", PeppolArea.PostAward, "T19", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T19.sch"], ["urn:fdc:peppol.eu:poacc:trns:catalogue:3"]),
        new("post-award-t58-3.0.17", "Peppol Catalogue Response (T58)", PeppolArea.PostAward, "T58", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T58.sch"], ["urn:fdc:peppol.eu:poacc:trns:catalogue_response:3"]),
        new("post-award-t71-3.0.17", "Peppol Message Level Response (T71)", PeppolArea.PostAward, "T71", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T71.sch"], ["urn:fdc:peppol.eu:poacc:trns:mlr:3"]),
        new("post-award-t76-3.0.17", "Peppol Order Response (T76)", PeppolArea.PostAward, "T76", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T76.sch"], ["urn:fdc:peppol.eu:poacc:trns:order_response:3"]),
        new("post-award-t77-3.0.17", "Peppol Punch Out (T77)", PeppolArea.PostAward, "T77", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T77.sch"], ["urn:fdc:peppol.eu:poacc:trns:punch_out:3"]),
        new("post-award-t110-3.0.17", "Peppol Order Agreement (T110)", PeppolArea.PostAward, "T110", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T110.sch"], ["urn:fdc:peppol.eu:poacc:trns:order_agreement:3"]),
        new("post-award-t111-3.0.17", "Peppol Invoice Response (T111)", PeppolArea.PostAward, "T111", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T111.sch"], ["urn:fdc:peppol.eu:poacc:trns:invoice_response:3"]),
        new("post-award-t114-3.0.17", "Peppol Order Change (T114)", PeppolArea.PostAward, "T114", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T114.sch"], ["urn:fdc:peppol.eu:poacc:trns:order_change:3"]),
        new("post-award-t115-3.0.17", "Peppol Order Cancellation (T115)", PeppolArea.PostAward, "T115", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T115.sch"], ["urn:fdc:peppol.eu:poacc:trns:order_cancellation:3"]),
        new("post-award-t116-3.0.17", "Peppol Order Response Advanced (T116)", PeppolArea.PostAward, "T116", "3.0.17", null, ["post-award/3.0.17/PEPPOLBIS-T116.sch"], ["urn:fdc:peppol.eu:poacc:trns:order_response_advanced:3"]),
        new("logistics-t120-1.3.1", "Peppol Advanced Despatch Advice (T120)", PeppolArea.Logistics, "T120", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T120.sch"], ["urn:fdc:peppol.eu:logistics:trns:advanced_despatch_advice:1"]),
        new("logistics-t122-1.3.1", "Peppol Weight Statement (T122)", PeppolArea.Logistics, "T122", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T122.sch"], ["urn:fdc:peppol.eu:logistics:trns:weight_statement:1"]),
        new("logistics-t123-1.3.1", "Peppol Transport Execution Plan Request (T123)", PeppolArea.Logistics, "T123", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T123.sch"], ["urn:fdc:peppol.eu:logistics:trns:transport_execution_plan_request:1"]),
        new("logistics-t124-1.3.1", "Peppol Transport Execution Plan (T124)", PeppolArea.Logistics, "T124", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T124.sch"], ["urn:fdc:peppol.eu:logistics:trns:transport_execution_plan:1"]),
        new("logistics-t125-1.3.1", "Peppol Waybill (T125)", PeppolArea.Logistics, "T125", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T125.sch"], ["urn:fdc:peppol.eu:logistics:trns:waybill:1"]),
        new("logistics-t126-1.3.1", "Peppol Transportation Status Request (T126)", PeppolArea.Logistics, "T126", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T126.sch"], ["urn:fdc:peppol.eu:logistics:trns:transportation_status_request:1"]),
        new("logistics-t127-1.3.1", "Peppol Transportation Status (T127)", PeppolArea.Logistics, "T127", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T127.sch"], ["urn:fdc:peppol.eu:logistics:trns:transportation_status:1"]),
        new("logistics-t128-1.3.1", "Peppol Receipt Advice (T128)", PeppolArea.Logistics, "T128", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T128.sch"], ["urn:fdc:peppol.eu:logistics:trns:receipt_advice:1"]),
        new("logistics-t129-1.3.1", "Peppol Application Response (T129)", PeppolArea.Logistics, "T129", "1.3.1", null, ["logistics/1.3.1/PEPPOLBIS-T129.sch"], ["urn:fdc:peppol.eu:logistics:trns:application_response:1"]),
        new("pre-award-t001-2026.12", "Peppol Expression of Interest Request (T001)", PeppolArea.PreAward, "T001", "2026.12", null, ["pre-award/2026.12/PEPPOL-T001.sch"], ["urn:fdc:peppol.eu:prac:trns:t001:1.3"]),
        new("pre-award-t002-2026.12", "Peppol Expression of Interest Response (T002)", PeppolArea.PreAward, "T002", "2026.12", null, ["pre-award/2026.12/PEPPOL-T002.sch"], ["urn:fdc:peppol.eu:prac:trns:t002:1.3"]),
        new("pre-award-t003-2026.12", "Peppol Tender Status Request (T003)", PeppolArea.PreAward, "T003", "2026.12", null, ["pre-award/2026.12/PEPPOL-T003.sch"], ["urn:fdc:peppol.eu:prac:trns:t003:1.3"]),
        new("pre-award-t004-2026.12", "Peppol Call for Tenders (T004)", PeppolArea.PreAward, "T004", "2026.12", null, ["pre-award/2026.12/PEPPOL-T004.sch"], ["urn:fdc:peppol.eu:prac:trns:t004:1.3"]),
        new("pre-award-t005-2026.12", "Peppol Tender (T005)", PeppolArea.PreAward, "T005", "2026.12", null, ["pre-award/2026.12/PEPPOL-T005.sch"], ["urn:fdc:peppol.eu:prac:trns:t005:1.3"]),
        new("pre-award-t006-2026.12", "Peppol Tender Receipt Notification (T006)", PeppolArea.PreAward, "T006", "2026.12", null, ["pre-award/2026.12/PEPPOL-T006.sch"], ["urn:fdc:peppol.eu:prac:trns:t006:1.3"]),
        new("pre-award-t007-2026.12", "Peppol Tendering Questions (T007)", PeppolArea.PreAward, "T007", "2026.12", null, ["pre-award/2026.12/PEPPOL-T007.sch"], ["urn:fdc:peppol.eu:prac:trns:t007:1.2"]),
        new("pre-award-t008-2026.12", "Peppol Tendering Answers (T008)", PeppolArea.PreAward, "T008", "2026.12", null, ["pre-award/2026.12/PEPPOL-T008.sch"], ["urn:fdc:peppol.eu:prac:trns:t008:1.2"]),
        new("pre-award-t009-2026.12", "Peppol Tender Clarification Request (T009)", PeppolArea.PreAward, "T009", "2026.12", null, ["pre-award/2026.12/PEPPOL-T009.sch"], ["urn:fdc:peppol.eu:prac:trns:t009:1.2"]),
        new("pre-award-t010-2026.12", "Peppol Tender Clarification (T010)", PeppolArea.PreAward, "T010", "2026.12", null, ["pre-award/2026.12/PEPPOL-T010.sch"], ["urn:fdc:peppol.eu:prac:trns:t010:1.2"]),
        new("pre-award-t011-2026.12", "Peppol Search Notice Request (T011)", PeppolArea.PreAward, "T011", "2026.12", null, ["pre-award/2026.12/PEPPOL-T011.sch"], ["urn:fdc:peppol.eu:prac:trns:t011:1.3"]),
        new("pre-award-t012-2026.12", "Peppol Search Notice Response (T012)", PeppolArea.PreAward, "T012", "2026.12", null, ["pre-award/2026.12/PEPPOL-T012.sch"], ["urn:fdc:peppol.eu:prac:trns:t012:1.3"]),
        new("pre-award-t013-2026.12", "Peppol Tender Withdrawal (T013)", PeppolArea.PreAward, "T013", "2026.12", null, ["pre-award/2026.12/PEPPOL-T013.sch"], ["urn:fdc:peppol.eu:prac:trns:t013:1.2"]),
        new("pre-award-t014-2026.12", "Peppol Tender Withdrawal Receipt Notification (T014)", PeppolArea.PreAward, "T014", "2026.12", null, ["pre-award/2026.12/PEPPOL-T014.sch"], ["urn:fdc:peppol.eu:prac:trns:t014:1.2"]),
        new("pre-award-t015-2026.12", "Peppol Publish Notice (T015)", PeppolArea.PreAward, "T015", "2026.12", null, ["pre-award/2026.12/PEPPOL-T015.sch"], ["urn:fdc:peppol.eu:prac:trns:t015:1.3"]),
        new("pre-award-t016-2026.12", "Peppol Notice Publication Response (T016)", PeppolArea.PreAward, "T016", "2026.12", null, ["pre-award/2026.12/PEPPOL-T016.sch"], ["urn:fdc:peppol.eu:prac:trns:t016:1.3"]),
        new("pre-award-t017-2026.12", "Peppol Awarding Notification (T017)", PeppolArea.PreAward, "T017", "2026.12", null, ["pre-award/2026.12/PEPPOL-T017.sch"], ["urn:fdc:peppol.eu:prac:trns:t017:1.2"]),
        new("pre-award-t018-2026.12", "Peppol Tendering Message Response (T018)", PeppolArea.PreAward, "T018", "2026.12", null, ["pre-award/2026.12/PEPPOL-T018.sch"], ["urn:fdc:peppol.eu:prac:trns:t018:1.2"]),
        new("pre-award-t019-2026.12", "Peppol Qualification (T019)", PeppolArea.PreAward, "T019", "2026.12", null, ["pre-award/2026.12/PEPPOL-T019.sch"], ["urn:fdc:peppol.eu:prac:trns:t019:1.2"]),
        new("pre-award-t020-2026.12", "Peppol Qualification Receipt Notification (T020)", PeppolArea.PreAward, "T020", "2026.12", null, ["pre-award/2026.12/PEPPOL-T020.sch"], ["urn:fdc:peppol.eu:prac:trns:t020:1.2"]),
        new("pre-award-t021-2026.12", "Peppol Unsubscribe from Procedure Request (T021)", PeppolArea.PreAward, "T021", "2026.12", null, ["pre-award/2026.12/PEPPOL-T021.sch"], ["urn:fdc:peppol.eu:prac:trns:t021:1.3"]),
        new("pre-award-t022-2026.12", "Peppol Unsubscribe from Procedure Response (T022)", PeppolArea.PreAward, "T022", "2026.12", null, ["pre-award/2026.12/PEPPOL-T022.sch"], ["urn:fdc:peppol.eu:prac:trns:t022:1.3"]),
        new("pre-award-t023-2026.12", "Peppol Qualification Response (T023)", PeppolArea.PreAward, "T023", "2026.12", null, ["pre-award/2026.12/PEPPOL-T023.sch"], ["urn:fdc:peppol.eu:prac:trns:t023:1.0"]),
        new("pre-award-t024-2026.12", "Peppol Invitation to Tender (T024)", PeppolArea.PreAward, "T024", "2026.12", null, ["pre-award/2026.12/PEPPOL-T024.sch"], ["urn:fdc:peppol.eu:prac:trns:t024:1.0"]),
        new("pre-award-t035-2026.12", "Peppol Pre-Award Catalogue Request (T035)", PeppolArea.PreAward, "T035", "2026.12", null, ["pre-award/2026.12/PEPPOL-T035.sch"], ["urn:fdc:peppol.eu:prac:trns:t035:1.0"]),
        new("pre-award-t036-2026.12", "Peppol Pre-Award Catalogue (T036)", PeppolArea.PreAward, "T036", "2026.12", null, ["pre-award/2026.12/PEPPOL-T036.sch"], ["urn:fdc:peppol.eu:prac:trns:t036:1.0"]),
    ];

    /// <summary>The rule set of an id (<see cref="PeppolRuleSet.Id"/>).</summary>
    /// <exception cref="KeyNotFoundException">No rule set has the id.</exception>
    public static PeppolRuleSet Get(string id)
    {
        return All.FirstOrDefault(r => r.Id == id) ?? throw new KeyNotFoundException($"No Peppol rule set has the id {id}.");
    }

    /// <summary>
    /// The rule set of a specification identifier (<c>cbc:CustomizationID</c>) on a day (today when <c>null</c>): an exact
    /// identifier of a rule set, else the one it starts with (an extension of it, as <c>…:3#ext</c>), else, for an identifier
    /// of EN 16931 (<c>urn:cen.eu:en16931:2017…</c>), the EN 16931 rules of the syntax. <c>null</c> when none fits.
    /// </summary>
    /// <param name="customizationId">The identifier.</param>
    /// <param name="syntax"><c>UBL</c> or <c>CII</c>: the syntax of an EN 16931 document (UBL when <c>null</c>).</param>
    /// <param name="on">The day of the document.</param>
    public static PeppolRuleSet? Find(string customizationId, string? syntax = null, DateOnly? on = null)
    {
        ArgumentNullException.ThrowIfNull(customizationId);
        var id = customizationId.Trim();

        // every Peppol BIS rule set is of UBL: a CII document gets the EN 16931 rules only
        var peppol = string.Equals(syntax, "CII", StringComparison.OrdinalIgnoreCase)
            ? []
            : All.Where(r => r.Area != PeppolArea.EN16931).ToList();
        var candidates = peppol.Where(r => r.CustomizationIds.Contains(id)).ToList();
        if (candidates.Count == 0)
        {
            candidates = peppol.Where(r => r.CustomizationIds.Any(c => id.StartsWith(c, StringComparison.Ordinal))).ToList();
        }

        if (candidates.Count == 0 && id.StartsWith(Cen, StringComparison.Ordinal))
        {
            syntax ??= "UBL";
            candidates = All.Where(r => r.Area == PeppolArea.EN16931 && string.Equals(r.Transaction, syntax, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return Release(candidates, on);
    }

    /// <summary>The rule set of the envelope (SBDH) on a day (today when <c>null</c>).</summary>
    public static PeppolRuleSet Envelope(DateOnly? on = null)
    {
        return Release(All.Where(r => r.Area == PeppolArea.Envelope).ToList(), on)!;
    }

    /// <summary>
    /// The rule set of a document (not of an envelope; see <see cref="PeppolValidator"/>), by its specification identifier,
    /// on a day (today when <c>null</c>). <c>null</c> when the document has no identifier or no rule set fits it.
    /// </summary>
    public static PeppolRuleSet? Detect(XDocument document, DateOnly? on = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var root = document.Root;
        if (root is null)
        {
            return null;
        }

        if (root.Name.Namespace == Rsm)
        {
            var guideline = root.Elements(Rsm + "ExchangedDocumentContext").Elements(Ram + "GuidelineSpecifiedDocumentContextParameter").Elements(Ram + "ID").FirstOrDefault();
            return guideline is null ? null : Find(guideline.Value, "CII", on);
        }

        var customization = root.Element(Cbc + "CustomizationID");
        if (customization is null)
        {
            return null;
        }

        var found = Find(customization.Value, "UBL", on);

        // the EN 16931, Billing and Self-Billing rules are for invoices and credit notes only
        if (found is { Area: PeppolArea.EN16931 or PeppolArea.Billing or PeppolArea.SelfBilling } && root.Name != UblInvoice + "Invoice" && root.Name != UblCreditNote + "CreditNote")
        {
            return null;
        }

        return found;
    }

    /// <summary>Whether the document is a Peppol Business Message Envelope (<c>StandardBusinessDocument</c> of SBDH).</summary>
    public static bool IsEnvelope(XDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Root?.Name == Sbdh + "StandardBusinessDocument";
    }

    // The newest release mandatory on the day (a release without a day is always valid), else the oldest.
    private static PeppolRuleSet? Release(List<PeppolRuleSet> candidates, DateOnly? on)
    {
        if (candidates.Count == 0)
        {
            return null;
        }

        var day = on ?? DateOnly.FromDateTime(DateTime.Today);
        var ordered = candidates.OrderBy(r => r.ValidFrom ?? DateOnly.MinValue).ThenBy(r => new Version(PadVersion(r.Version))).ToList();
        return ordered.LastOrDefault(r => (r.ValidFrom ?? DateOnly.MinValue) <= day) ?? ordered[0];
    }

    private static string PadVersion(string version)
    {
        var parts = version.Split('.');
        return parts.Length == 1 ? version + ".0" : version;
    }
}
