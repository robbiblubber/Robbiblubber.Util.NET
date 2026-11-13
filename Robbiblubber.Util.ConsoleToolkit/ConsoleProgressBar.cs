namespace Robbiblubber.Util.ConsoleToolkit;



/// <summary>This class provides a console progress bar.</summary>
public class ConsoleProgressBar : ConsoleProgressBarBase
{
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected members                                                                                              //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Minimum value.</summary>
    protected int _Minimum = 0;

    /// <summary>Maximum value.</summary>
    protected int _Maximum = 100;

    /// <summary>Current value.</summary>
    protected int _Value = 0;

    /// <summary>Length of the last output. This is used to clear the line if the new output is shorter than the previous one.</summary>
    protected int _LastLength = 0;



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                              //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Gets or sets the percentage color.</summary>
    public virtual ConsoleColor PercentageColor
    {
        get;
        set;
    } = Console.ForegroundColor;


    /// <summary>Gets or sets if the percentage should be shown.</summary>
    public virtual bool ShowPercentage
    {
        get;
        set;
    } = true;


    /// <summary>Gets or sets the minimum progress value.</summary>
    public virtual int Minimum
    {
        get { return _Minimum; }
        set
        {
            if(value > _Maximum) { throw new ArgumentOutOfRangeException(nameof(value), "Minimum must not exceed maximum."); }

            _Minimum = value;
            if(_Value < _Minimum)
            {
                _Value = _Minimum;
            }

            Draw();
        }
    }


    /// <summary>Gets or sets the maximum progress value.</summary>
    public virtual int Maximum
    {
        get { return _Maximum; }
        set
        {
            if(value < _Minimum) { throw new ArgumentOutOfRangeException(nameof(value), "Maximum must not be below minimum."); }

            _Maximum = value;
            if(_Value > _Maximum)
            {
                _Value = _Maximum;
            }

            Draw();
        }
    }


    /// <summary>Gets or sets the current progress value.</summary>
    public virtual int Value
    {
        get { return _Value; }
        set
        {
            value = Math.Clamp(value, _Minimum, _Maximum);

            if(_Value == value)
            {
                return;
            }

            _Value = value;
            Draw();
        }
    }



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                 //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Shows the progress bar.</summary>
    public virtual void Show()
    {
        Draw();
    }



    /// <summary>Draws the progress bar.</summary>
    public virtual void Draw()
    {
        ConsoleColor oldBackground = Console.BackgroundColor;
        ConsoleColor oldForeground = Console.ForegroundColor;

        try
        {
            double percent = (_Maximum == _Minimum) ? 1.0 : (((double) _Value - _Minimum) / ((double) _Maximum - _Minimum));
            percent = Math.Clamp(percent, 0.0, 1.0);

            int filled = (int)Math.Round(percent * BarSize);

            Console.Write('\r');

            if(HasBrackets)
            {
                Console.ForegroundColor = BracketsColor;
                Console.Write(OpeningBracket);
            }

            for(int i = 0; i < BarSize; i++)
            {
                if(i < filled)
                {
                    Console.BackgroundColor = FilledBackgroundColor;
                    Console.ForegroundColor = FilledForegroundColor;
                }
                else
                {
                    Console.BackgroundColor = EmptyBackgroundColor;
                    Console.ForegroundColor = EmptyForegroundColor;
                }

                Console.Write(i < filled ? FilledField : EmptyField);
            }

            Console.BackgroundColor = oldBackground;
            Console.ForegroundColor = BracketsColor;

            if(HasBrackets)
            {
                Console.Write(ClosingBracket);
            }

            if(ShowPercentage)
            {
                Console.Write(' ');

                Console.ForegroundColor = PercentageColor;
                Console.BackgroundColor = oldBackground;

                Console.Write($"{percent * 100,3:0}%");
            }

            if(!string.IsNullOrWhiteSpace(Text))
            {
                Console.Write(' ');

                Console.ForegroundColor = StatusColor;
                Console.Write(Text);
            }

            int len = BarSize + (HasBrackets ? 2 : 0) + (ShowPercentage ? 5 : 0);
            if(!string.IsNullOrWhiteSpace(Text)) { len += Text.Length + 1; }
            if(len < _LastLength) { Console.Write(new string(' ', _LastLength - len)); }

            _LastLength = len;
        }
        finally
        {
            Console.ForegroundColor = oldForeground;
            Console.BackgroundColor = oldBackground;
        }
    }


    /// <summary>Finishes the progress bar and starts a new line.</summary>
    public virtual void Finish()
    {
        Draw();
        Console.WriteLine();
        _LastLength = 0;
    }


    /// <summary>Clears the progress bar from the console.</summary>
    public virtual void Clear()
    {
        Console.Write('\r');
        Console.Write(new string(' ', _LastLength));
        Console.Write('\r');
        _LastLength = 0;
    }
}