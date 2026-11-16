using NSkia.Runtime;

namespace NSkia.Gpu.Ganesh
{
    public partial class GrDirectContext
    {
        partial void OnCreated()
        {
            if (Owns)
            {
                ReleaseQueue.EnableQueuing();
                ReleaseQueue.RecordContextThread();
            }
        }

        /// <summary>Drains the release queue before the context goes away (spec section 7.4).</summary>
        protected override void OnDisposing() => ReleaseQueue.Drain();
    }
}

namespace NSkia.Gpu.Graphite
{
    public partial class Context
    {
        partial void OnCreated()
        {
            if (Owns)
            {
                ReleaseQueue.EnableQueuing();
                ReleaseQueue.RecordContextThread();
            }
        }

        /// <summary>Drains the release queue before the context goes away (spec section 7.4).</summary>
        protected override void OnDisposing() => ReleaseQueue.Drain();
    }
}
