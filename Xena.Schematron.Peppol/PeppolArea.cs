namespace Xena.Schematron.Peppol;

/// <summary>The family of a <see cref="PeppolRuleSet"/>.</summary>
public enum PeppolArea
{
    /// <summary>The European standard EN 16931 (CEN/TC 434) alone, for UBL or CII.</summary>
    EN16931,

    /// <summary>Peppol BIS Billing 3.0: invoices and credit notes (UBL), with the EN 16931 rules.</summary>
    Billing,

    /// <summary>Peppol BIS Self-Billing 3.0 (UBL), with the EN 16931 rules.</summary>
    SelfBilling,

    /// <summary>The Peppol Business Message Envelope (SBDH) around a Billing or Self-Billing document.</summary>
    Envelope,

    /// <summary>The post-award Peppol BIS 3 transactions other than billing: ordering, despatch, catalogue, responses.</summary>
    PostAward,

    /// <summary>Peppol Logistics: advanced despatch, receipt, weight statement, transport.</summary>
    Logistics,

    /// <summary>Peppol pre-award eProcurement: notices, tenders, qualification, catalogues.</summary>
    PreAward,
}
