using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Rendering;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Kernel;

/// <summary>Driving the grid through the engine contract keeps the steady-state frame and tick allocation-free (#444).</summary>
[Collection(nameof(RenderAllocationCollection))]
public class KumikoGridEngineAllocationTests
{
    public sealed class Row
    {
        public string Name { get; set; } = "";
        public int Quantity { get; set; }
    }

    [Fact]
    public void SteadyStateRenderAndTick_ThroughTheEngine_AllocateNothing()
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", PropertyName = nameof(Row.Name), Width = 120 },
            new KumikoColumn { Header = "Qty", PropertyName = nameof(Row.Quantity), Width = 80, ColumnType = KumikoColumnType.Numeric },
        });
        source.SetItems(Enumerable.Range(0, 200).Select(i => new Row { Name = $"R{i}", Quantity = i }).ToList());
        var engine = new KumikoGridEngine(source);
        var host = new FakeEngineHost(engine, 400, 600);
        host.Attach();
        var ctx = new NoOpDrawingContext();

        for (int i = 0; i < 20; i++)
        {
            engine.Render(ctx, 400, 600);
            engine.Tick(16f);
        }

        long least = long.MaxValue;
        for (int attempt = 0; attempt < 3 && least > 0; attempt++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                engine.Render(ctx, 400, 600);
                engine.Tick(16f);
            }
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.Equal(0, least);
    }
}
