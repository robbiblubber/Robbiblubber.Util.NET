namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _PositionedText                                                                                          //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>Represents a piece of text with its position on the page.</summary>
    protected readonly record struct _PositionedText
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public constructors                                                                                          //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Creates a new instance of this struct.</summary>
        /// <param name="text">The text content.</param>
        /// <param name="left">The left position.</param>
        /// <param name="right">The right position.</param>
        /// <param name="bottom">The bottom position.</param>
        /// <param name="top">The top position.</param>
        public _PositionedText(string text, double left, double right, double bottom, double top)
        {
            Text = text;
            Left = left;
            Right = right;
            Bottom = bottom;
            Top = top;
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the text content of this positioned text.</summary>
        public string Text
        {
            get; init;
        }


        /// <summary>Gets the left position of this text.</summary>
        public double Left
        {
            get; init;
        }


        /// <summary>Gets the right position of this text.</summary>
        public double Right
        {
            get; init;
        }


        /// <summary>Gets the bottom position of this text.</summary>
        public double Bottom
        {
            get; init;
        }


        /// <summary>Gets the top position of this text.</summary>
        public double Top
        {
            get; init;
        }


        /// <summary>Gets the width of this text.</summary>
        public double Width
        {
            get { return Right - Left; }
        }


        /// <summary>Gets the height of this text.</summary>
        public double Height
        {
            get { return Top - Bottom; }
        }


        /// <summary>Gets the vertical center position of this text.</summary>
        public double VerticalCenter
        {
            get { return (Top + Bottom) / 2.0; }
        }


        /// <summary>Gets the horizontal center position of this text.</summary>
        public double HorizontalCenter
        {
            get { return (Left + Right) / 2.0; }
        }
    }
}
