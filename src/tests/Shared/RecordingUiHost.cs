using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;

namespace Broiler.UI.Testing;

/// <summary>
/// A host without a window that records what the session asks of it. Compiled into every test project (see
/// Directory.Build.props). A test that needs more of the host, such as a clipboard, derives from it.
/// </summary>
internal class RecordingUiHost(BSize viewportSize, double scale = 1) : IUiHost
{
    public BSize ViewportSize { get; set; } = viewportSize;

    public double Scale { get; set; } = scale;

    public List<UiInvalidation> Invalidations { get; } = [];

    public List<BRenderList> Presented { get; } = [];

    public List<int> RequestedCapacities { get; } = [];

    public BRenderList CreateRenderList(int capacity = 0)
    {
        RequestedCapacities.Add(capacity);
        return new BRenderList(capacity);
    }

    public void Invalidate(UiInvalidation invalidation) => Invalidations.Add(invalidation);

    public void Present(BRenderList renderList) => Presented.Add(renderList);
}
