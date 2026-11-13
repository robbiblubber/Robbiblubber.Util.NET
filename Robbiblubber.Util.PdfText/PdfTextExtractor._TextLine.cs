namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _Line                                                                                                    //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This class represents a line of text.</summary>
    protected class _Line
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets or sets the vertical center of this line, used for grouping words into lines.</summary>
        public double Center
        {
            get; set;
        }


        /// <summary>Gets the list of words that belong to this line.</summary>
        public List<_PositionedText> Words
        {
            get;
        } = new();
    }
}
