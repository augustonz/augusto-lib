using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AugustoLib.Localization;
using UnityEngine;

namespace AugustoLib.Loading
{
    /// <summary>Example boot step that just waits (splash screens, testing the loading screen).</summary>
    [CreateAssetMenu(menuName = "AugustoLib/Boot Steps/Delay", fileName = "DelayBootStep")]
    public sealed class DelayBootStep : BootStep
    {
        [Min(0f)] public float seconds = 1f;

        public override async Task RunAsync(IProgress<float> progress, CancellationToken cancellationToken)
        {
            var timer = UnscaledTimer.StartNew();
            while (timer.Elapsed < seconds)
            {
                progress.Report(timer.Elapsed / seconds);
                await Awaitable.NextFrameAsync(cancellationToken);
            }
        }
    }
}
