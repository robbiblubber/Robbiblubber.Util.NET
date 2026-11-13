namespace Robbiblubber.Util.PdfText;

using System.Collections.Concurrent;

using Tesseract;

using static System.Runtime.InteropServices.JavaScript.JSType;


partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _TesseractEnginePool                                                                                     //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    /// <summary>This class provides a thread-safe pool of TesseractEngine instances.</summary>
    protected class _TesseractEnginePool: IDisposable
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // protected members                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Thread-safe collection of available TesseractEngine instances.</summary>
        protected readonly ConcurrentBag<TesseractEngine> _Available = new();

        /// <summary>Thread-safe collection of all TesseractEngine instances created by this pool.</summary>
        protected readonly ConcurrentBag<TesseractEngine> _All = new();

        /// <summary>Factory function to create new TesseractEngine instances.</summary>
        protected readonly Func<TesseractEngine> _Factory;

        /// <summary>Semaphore to limit the number of concurrent TesseractEngine instances.</summary>
        protected readonly SemaphoreSlim _Gate;



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // constructors                                                                                                 //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Creates a new instance of this class.</summary>
        /// <param name="maxEngines">Maximum number of TesseractEngine instances allowed.</param>
        /// <param name="factory">Factory function to create new TesseractEngine instances.</param>
        public _TesseractEnginePool(int maxEngines, Func<TesseractEngine> factory)
        {
            _Factory = factory;
            _Gate = new SemaphoreSlim(maxEngines, maxEngines);
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public methods                                                                                               //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Rents a TesseractEngine instance from the pool. If no instances are available, waits until one is returned.</summary>
        /// <returns>Returns a TesseractEngine instance.</returns>
        public TesseractEngine Rent()
        {
            _Gate.Wait();

            try
            {
                if(_Available.TryTake(out TesseractEngine? engine)) { return engine; }

                engine = _Factory();

                try
                {
                    _All.Add(engine);
                }
                catch { engine.Dispose(); throw; }

                return engine;
            }
            catch { _Gate.Release(); throw; }
        }


        /// <summary>Returns a TesseractEngine instance to the pool, making it available for other threads.</summary>
        /// <param name="engine">The TesseractEngine instance to return.</param>
        public void Return(TesseractEngine engine)
        {
            _Available.Add(engine);
            _Gate.Release();
        }



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // [interface] IDisposable                                                                                      //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Releases all resources used by the instance, including all TesseractEngine instances in the pool.</summary>
        public void Dispose()
        {
            foreach(TesseractEngine engine in _All) { engine.Dispose(); }
            _Gate.Dispose();
        }
    }
}
