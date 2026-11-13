namespace Robbiblubber.Util.ConsoleToolkit;

using System.Text;



/// <summary>This class provides a console spinner for indicating ongoing operations.</summary>
public class ConsoleSpinner
{
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public constants                                                                                               //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Dots spinner frames.</summary>
    public const string DOTS = "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏";

    /// <summary>Arrows spinner frames.</summary>
    public const string ARROWS = "←↖↑↗→↘↓↙";

    /// <summary>Bounce spinner frames.</summary>
    public const string BOUNCE = "⣾⣷⣯⣟⡿⣻⣽⣾";

    /// <summary>Line spinner frames.</summary>
    public const string LINE = @"/-\|";

    /// <summary>Heart spinner frames.</summary>
    public const string HEART = "♡♥";

    /// <summary>Moon spinner frames.</summary>
    public const string MOON = "◐◓◑◒";



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected members                                                                                              //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Synchronization object for drawing and frame changes.</summary>
    protected readonly object _Sync = new();

    /// <summary>Serializes starting and stopping the animation.</summary>
    protected readonly SemaphoreSlim _Lifecycle = new(1, 1);

    /// <summary>Spinner frames.</summary>
    protected string _Frames = DOTS;

    /// <summary>Frame interval in milliseconds.</summary>
    protected int _Interval = 80;

    /// <summary>Current frame index.</summary>
    protected int _CurrentFrame = 0;

    /// <summary>Length of the last output.</summary>
    protected int _LastLength = 0;

    /// <summary>Task for the spinner animation.</summary>
    protected Task? _Task = null;

    /// <summary>Cancellation token source for the spinner animation.</summary>
    protected CancellationTokenSource? _TokenSource = null;



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // protected methods                                                                                              //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Draws the spinner.</summary>
    protected virtual void _Draw()
    {
        lock(_Sync)
        {
            Encoding oldEnc = Console.OutputEncoding;

            ConsoleColor oldBackground = Console.BackgroundColor;
            ConsoleColor oldForeground = Console.ForegroundColor;

            try
            {
                Console.OutputEncoding = Encoding.UTF8;
                Console.ForegroundColor = SpinnerForegroundColor;
                Console.BackgroundColor = SpinnerBackgroundColor;

                Console.Write("\r");
                Console.Write(_Frames[_CurrentFrame]);
                
                Console.ForegroundColor = TextForegroundColor;
                Console.BackgroundColor = TextBackgroundColor;

                string? text = Text;
                int len = 1;
                if(!string.IsNullOrEmpty(text))
                {
                    Console.Write(" " + text);
                    len += text.Length + 1;
                }
                if(_LastLength > len) { Console.Write(new string(' ', _LastLength - len)); }

                _LastLength = len;
                _CurrentFrame = (_CurrentFrame + 1) % _Frames.Length;
            }
            finally
            {
                Console.ForegroundColor = oldForeground;
                Console.BackgroundColor = oldBackground;
                Console.OutputEncoding = oldEnc;
            }
        }
    }


    /// <summary>Animates the spinner until the specified cancellation token is canceled.</summary>
    /// <param name="cancellationToken">The cancellation token to cancel the spinner animation.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    protected virtual async Task _AnimateAsync(CancellationToken cancellationToken = default)
    {
        while(!cancellationToken.IsCancellationRequested)
        {
            _Draw();
            await Task.Delay(Interval, cancellationToken).ConfigureAwait(false);
        }
    }



    /// <summary>Stops the animation, releases its resources and updates the final display.</summary>
    /// <param name="clear">Whether to clear the display.</param>
    /// <param name="text">The final status text.</param>
    /// <param name="updateText">Whether to draw the final status text.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    protected virtual async Task _StopAsync(bool clear, string? text, bool updateText)
    {
        await _Lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            try
            {
                if(_TokenSource != null)
                {
                    _TokenSource.Cancel();
                    if(_Task != null)
                    {
                        try { await _Task.ConfigureAwait(false); }
                        catch(OperationCanceledException) when(_TokenSource.IsCancellationRequested) { }
                    }
                }
            }
            finally
            {
                _Task = null;
                _TokenSource?.Dispose();
                _TokenSource = null;
                if(clear) { Clear(); }
            }

            if(updateText)
            {
                Text = text;
                _Draw();
            }
        }
        finally { _Lifecycle.Release(); }
    }



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public properties                                                                                              //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>Gets or sets the spinner frames. You can customize this to create different spinner styles.</summary>
    public string Frames
    {
        get { lock(_Sync) { return _Frames; } }
        set
        {
            if(string.IsNullOrEmpty(value)) { throw new ArgumentException("At least one spinner frame is required.", nameof(value)); }

            lock(_Sync)
            {
                _Frames = value;
                _CurrentFrame %= _Frames.Length;
            }
        }
    }


    /// <summary>Gets or sets the text to display next to the spinner.</summary>
    public string? Text
    {
        get; set;
    } = null;


    /// <summary>Gets or sets the spinner foreground color.</summary>
    public ConsoleColor SpinnerForegroundColor
    {
        get; set;
    } = Console.ForegroundColor;


    /// <summary>Gets or sets the spinner background color.</summary>
    public ConsoleColor SpinnerBackgroundColor
    {
        get; set;
    } = Console.BackgroundColor;


    /// <summary>Gets or sets the text foreground color.</summary>
    public ConsoleColor TextForegroundColor
    {
        get; set;
    } = Console.ForegroundColor;


    /// <summary>Gets or sets the text background color.</summary>
    public ConsoleColor TextBackgroundColor
    {
        get; set;
    } = Console.BackgroundColor;


    /// <summary>Gets or sets the interval in milliseconds between frame updates.</summary>
    public int Interval
    {
        get { return Volatile.Read(ref _Interval); }
        set
        {
            if(value <= 0) { throw new ArgumentOutOfRangeException(nameof(value), "Interval must be positive."); }
            Volatile.Write(ref _Interval, value);
        }
    }



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // public methods                                                                                                 //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Clears the spinner from the console.</summary>
    public virtual void Clear()
    {
        lock(_Sync)
        {
            Console.Write("\r");
            Console.Write(new string(' ', _LastLength));
            Console.Write("\r");
            _LastLength = 0;
        }
    }


    /// <summary>Starts the spinner animation.</summary>
    /// <param name="text">The text to display next to the spinner.</param>
    public void Start(string? text = null)
    {
        _Lifecycle.Wait();
        try
        {
            Text = text;
            if(_Task != null)
            {
                if(!_Task.IsCompleted) { return; }

                try { _Task.GetAwaiter().GetResult(); }
                finally
                {
                    _Task = null;
                    _TokenSource?.Dispose();
                    _TokenSource = null;
                }
            }

            _TokenSource = new CancellationTokenSource();
            CancellationToken token = _TokenSource.Token;
            _Task = Task.Run(() => _AnimateAsync(token));
        }
        finally { _Lifecycle.Release(); }
    }


    /// <summary>Stops the spinner animation and waits for the last frame to finish.</summary>
    /// <param name="clear">Whether to clear the spinner from the console after stopping.</param>
    public void Stop(bool clear = false)
    {
        StopAsync(clear).GetAwaiter().GetResult();
    }


    /// <summary>Stops the spinner animation and draws the specified final text.</summary>
    /// <param name="text">The text to display next to the spinner.</param>
    public void Stop(string text)
    {
        StopAsync(text).GetAwaiter().GetResult();
    }


    /// <summary>Stops the spinner animation asynchronously and waits for the last frame to finish.</summary>
    /// <param name="clear">Whether to clear the spinner from the console after stopping.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task StopAsync(bool clear = false)
    {
        return _StopAsync(clear, null, false);
    }


    /// <summary>Stops the spinner animation asynchronously and draws the specified final text.</summary>
    /// <param name="text">The text to display next to the spinner.</param>
    /// <returns>Returns a task that represents the asynchronous operation.</returns>
    public Task StopAsync(string text)
    {
        return _StopAsync(false, text, true);
    }
}
