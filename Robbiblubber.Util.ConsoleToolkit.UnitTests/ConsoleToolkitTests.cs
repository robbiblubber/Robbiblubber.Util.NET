namespace Robbiblubber.Util.ConsoleToolkit.UnitTests;



/// <summary>Tests the console toolkit.</summary>
[TestFixture][NonParallelizable]
public class ConsoleToolkitTests
{
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // test methods                                                                                                   //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>Tests the progress bar ranges.</summary>
    [Test]
    public void ProgressRanges()
    {
        _SilentProgressBar bar = new();
        Assert.Throws<ArgumentOutOfRangeException>(() => bar.Minimum = 101);
        Assert.Throws<ArgumentOutOfRangeException>(() => bar.Maximum = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => bar.BarSize = -1);
        Assert.That(bar.Minimum == 0 && bar.Maximum == 100, Is.True, "Rejected bounds changed the range.");
        Assert.That(bar.BarSize, Is.EqualTo(12), "Rejected size changed the bar.");

        bar.Value = 200;
        Assert.That(bar.Value, Is.EqualTo(100), "Upper bound was not applied.");
        bar.Value = -10;
        Assert.That(bar.Value, Is.EqualTo(0), "Lower bound was not applied.");
        bar.Minimum = 20;
        Assert.That(bar.Value, Is.EqualTo(20), "Raising the minimum did not adjust the value.");
        bar.Maximum = 20;
        Assert.That(bar.Value, Is.EqualTo(20), "Equal bounds were not accepted.");
        bar.Maximum = 300;
        bar.Minimum = 200;
        Assert.That(bar.Value, Is.EqualTo(200), "Moving the range did not adjust the value.");
    }


    /// <summary>Tests the progress bar output.</summary>
    [Test]
    public void ProgressOutput()
    {
        TextWriter original = Console.Out;
        using StringWriter output = new();
        Console.SetOut(output);
        try
        {
            ConsoleProgressBar bar = new();
            bar.Minimum = int.MinValue;
            bar.Maximum = int.MaxValue;
            output.GetStringBuilder().Clear();
            bar.Show();
            Assert.That(output.ToString(), Does.Contain(" 50%"), "The full integer range did not show 50% at zero.");

            bar.Text = "Long status";
            bar.Draw();
            bar.Text = "X";
            output.GetStringBuilder().Clear();
            bar.Draw();
            Assert.That(output.ToString(), Does.EndWith("X" + new string(' ', 10)), "A shorter status left stale characters.");
            output.GetStringBuilder().Clear();
            bar.Clear();
            Assert.That(output.ToString(), Is.EqualTo("\r" + new string(' ', 21) + "\r"), "The bar cleared the wrong number of characters.");

            bar.Minimum = 0;
            bar.Maximum = 0;
            output.GetStringBuilder().Clear();
            bar.Show();
            Assert.That(output.ToString(), Does.Contain("100%"), "Equal bounds did not show 100%.");
        }
        finally { Console.SetOut(original); }
    }


    /// <summary>Tests the spinner parameters.</summary>
    [Test]
    public void SpinnerParameters()
    {
        _ProbeSpinner spinner = new();
        Assert.Throws<ArgumentException>(() => spinner.Frames = "");
        Assert.Throws<ArgumentException>(() => spinner.Frames = null!);
        Assert.Throws<ArgumentOutOfRangeException>(() => spinner.Interval = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => spinner.Interval = -1);
        Assert.That(spinner.Interval == 80 && spinner.Frames == ConsoleSpinner.DOTS, Is.True, "Rejected parameters changed the spinner.");
        spinner.SelectLastFrame();
        spinner.Frames = ".";
        Assert.That(spinner.FrameIndex, Is.EqualTo(0), "A shorter frame sequence retained an invalid index.");
    }


    /// <summary>Tests the spinner lifecycle.</summary>
    [Test]
    public async Task SpinnerLifecycle()
    {
        _ProbeSpinner spinner = new();
        spinner.Start("Working...");
        await spinner.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Task stop = spinner.StopAsync(true);
        Assert.That(stop.IsCompleted, Is.False, "StopAsync did not wait for the animation.");
        spinner.Release.TrySetResult(true);
        await stop.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(spinner.ClearedAfterCompletion, Is.True, "The display was cleared before the animation completed.");
        Assert.That(spinner.ResourcesReleased, Is.True, "StopAsync retained animation resources.");
        await spinner.StopAsync();

        spinner.Prepare();
        spinner.Start("Again...");
        await spinner.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        spinner.Release.TrySetResult(true);
        await Task.Run(() => spinner.Stop("Done.")).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(spinner.FinalText == "Done." && spinner.ResourcesReleased, Is.True, "Synchronous stop did not finish the display.");
    }


    /// <summary>Tests that a spinner can be restarted while running.</summary>
    [Test]
    public async Task SpinnerCancellation()
    {
        _CancellationSpinner spinner = new();
        spinner.Start("Working...");
        await spinner.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        spinner.Start("Updated...");
        await spinner.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(spinner.Text, Is.EqualTo("Updated..."), "Start did not update a running spinner.");
        Assert.That(spinner.ResourcesReleased, Is.True, "Expected cancellation retained resources.");
        spinner.Stop();
    }


    /// <summary>Tests that a spinner can be stopped after an error.</summary>
    [Test]
    public async Task SpinnerErrors()
    {
        _ProbeSpinner spinner = new() { Fail = true };
        spinner.Start();
        await spinner.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        spinner.Release.TrySetResult(true);
        InvalidOperationException? error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await spinner.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        });
        Assert.That(error!.Message, Is.EqualTo("Animation failure."));
        Assert.That(spinner.ResourcesReleased, Is.True, "Animation resources were retained after an error.");
    }



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _SilentProgressBar                                                                                     //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>A progress bar that does not draw to the console.</summary>
    internal class _SilentProgressBar: ConsoleProgressBar
    {
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // [override] ConsoleProgressBar                                                                              //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <inheritdoc/>
        public override void Draw()
        {}
    }



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _ProbeSpinner                                                                                          //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>A spinner that can be probed for its state.</summary>
    internal class _ProbeSpinner: ConsoleSpinner
    {
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public members                                                                                             //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Task completion source that is completed when the spinner enters its animation loop.</summary>
        public TaskCompletionSource<bool> Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Task completion source that is completed when the spinner is released from its animation loop.</summary>
        public TaskCompletionSource<bool> Release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Indicates whether the spinner was cleared after its animation completed.</summary>
        public bool ClearedAfterCompletion;

        /// <summary>Indicates whether the spinner should throw an exception when it is released.</summary>
        public bool Fail;

        /// <summary>Text that was drawn when the spinner was released.</summary>
        public string? FinalText;



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                          //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets the index of the current frame.</summary>
        public int FrameIndex 
        {
            get { return _CurrentFrame; }
        }


        /// <summary>Gets a value indicating whether the spinner has released its resources.</summary>
        public bool ResourcesReleased
        {
            get { return _Task == null && _TokenSource == null; }
        }



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public methods                                                                                             //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Selects the last frame in the spinner's frame sequence.</summary>
        public void SelectLastFrame() 
        {
            _CurrentFrame = Frames.Length - 1; 
        }


        /// <summary>Prepares the spinner for a new animation.</summary>
        public void Prepare()
        {
            Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // [override] ConsoleSpinner                                                                                  //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <inheritdoc/>
        protected override async Task _AnimateAsync(CancellationToken cancellationToken = default)
        {
            Entered.TrySetResult(true);
            await Release.Task.ConfigureAwait(false);
            if(Fail) { throw new InvalidOperationException("Animation failure."); }
        }


        /// <inheritdoc/>
        protected override void _Draw()
        {
            FinalText = Text; 
        }


        /// <inheritdoc/>
        public override void Clear()
        {
            ClearedAfterCompletion = _Task == null || _Task.IsCompleted; 
        }
    }



    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _CancellationSpinner                                                                                   //
    ////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>A spinner that can be cancelled and restarted.</summary>
    internal class _CancellationSpinner: ConsoleSpinner
    {
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public members                                                                                             //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Task completion source that is completed when the spinner enters its animation loop.</summary>
        public TaskCompletionSource<bool> Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public properties                                                                                          //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Gets a value indicating whether the spinner has released its resources.</summary>
        public bool ResourcesReleased
        {
            get { return _Task == null && _TokenSource == null; } 
        }



        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // [override] ConsoleSpinner                                                                                  //
        ////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <inheritdoc/>
        protected override void _Draw() { Entered.TrySetResult(true); }
    }
}
