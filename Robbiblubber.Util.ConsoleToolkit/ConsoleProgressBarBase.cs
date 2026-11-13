namespace Robbiblubber.Util.ConsoleToolkit;



/// <summary>This class provides a base implementation of a console progress bar.</summary>
public abstract class ConsoleProgressBarBase
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected members                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Bar size.</summary>
    protected int _BarSize = 12;



    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                                //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>Gets or sets the background color for empty bar characters.</summary>
    public virtual ConsoleColor EmptyBackgroundColor
    {
        get; set; 
    } = Console.BackgroundColor;


    /// <summary>Gets or sets the foreground color for empty bar characters.</summary>
    public virtual ConsoleColor EmptyForegroundColor
    {
        get; set; 
    } = Console.ForegroundColor;


    /// <summary>Gets or sets the background color for filled bar characters.</summary>
    public virtual ConsoleColor FilledBackgroundColor
    {
        get; set; 
    } = Console.ForegroundColor;


    /// <summary>Gets or sets the foreground color for filled bar characters.</summary>
    public virtual ConsoleColor FilledForegroundColor
    {
        get; set; 
    } = Console.ForegroundColor;


    /// <summary>Gets or sets the brackets color.</summary>
    public virtual ConsoleColor BracketsColor
    {
        get; set; 
    } = Console.ForegroundColor;


    /// <summary>Gets or sets the status color.</summary>
    public virtual ConsoleColor StatusColor
    {
        get; set; 
    } = Console.ForegroundColor;


    /// <summary>Gets or sets the progress bar text.</summary>
    public virtual string? Text
    {
        get; set;
    }


    /// <summary>Gets or sets the bar size.</summary>
    public virtual int BarSize
    {
        get { return _BarSize; }
        set
        {
            if(value < 0) { throw new ArgumentOutOfRangeException(nameof(value), "Bar size must not be negative."); }
            _BarSize = value;
        }
    }


    /// <summary>Gets or sets if the progress bar has brackets.</summary>
    public virtual bool HasBrackets
    {
        get; set; 
    } = true;


    /// <summary>Gets or sets the opening bracket character.</summary>
    public virtual char OpeningBracket
    {
        get; set;
    } = '[';


    /// <summary>Gets or sets the closing bracket character.</summary>
    public virtual char ClosingBracket
    {
        get; set;
    } = ']';


    /// <summary>Gets or sets the empty field character.</summary>
    public virtual char EmptyField
    {
        get; set;
    } = ' ';


    /// <summary>Gets or sets the filled field character.</summary>
    public virtual char FilledField
    {
        get; set;
    } = ' ';
}
