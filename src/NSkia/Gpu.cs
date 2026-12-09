using Avalonia.NSkia.Runtime;

namespace Avalonia.NSkia.Gpu.Ganesh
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

        /// <summary>Drains the release queue before the context goes away.</summary>
        protected override void OnDisposing() => ReleaseQueue.Drain();
    }
}

namespace Avalonia.NSkia.Gpu.Graphite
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

        /// <summary>Drains the release queue before the context goes away.</summary>
        protected override void OnDisposing() => ReleaseQueue.Drain();
    }
}
