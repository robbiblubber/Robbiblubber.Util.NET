namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [enum] TableFormat                                                                                               //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>This enumeration defines the supported table formats for text extraction.</summary>
    public enum TableFormat: int
    {
        /// <summary>Output tables in Markdown format.</summary>
        MARKDOWN = 0,
        /// <summary>Output tables in TSV (Tab-Separated Values) format.</summary>
        TSV = 1
    }
}
