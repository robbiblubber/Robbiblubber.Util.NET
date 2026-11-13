namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [enum] PageSource                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This enumeration indicates the source of the extracted text for a page.</summary>
    public enum PageSource: int
    {
        /// <summary>The text was extracted using native PDF text extraction methods.</summary>
        NATIVE = 0,
        /// <summary>The text was extracted using OCR.</summary>
        OCR = 1
    }
}
