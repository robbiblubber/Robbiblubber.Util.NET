namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [enum] Mode		                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	
	/// <summary>This enumeration defines the modes for text extraction from PDF documents.</summary>
	public enum Mode: int
	{
		/// <summary>Extracts text based on the layout of the PDF document, preserving the original formatting and structure as much as possible.
		///          This is likely to be the most useful for human readers.</summary>
		LAYOUT_TEXT = 0,
		/// <summary>Extracts text from structured tables within the PDF document. This may be preferable for data analysis and automated processing.</summary>
		STRUCTURED_TABLES = 1
	}
}
