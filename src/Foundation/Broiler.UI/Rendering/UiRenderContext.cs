using System;
using System.Collections.Generic;
using Broiler.Graphics;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.RenderList;

namespace Broiler.UI;

public sealed class UiRenderContext
{
    private readonly List<Action<UiRenderContext>> _deferredRender = [];
    private readonly List<BRect> _clips = [];

    public UiRenderContext(BRenderList renderList, UiSession session, IUiHost host)
    {
        RenderList = renderList ?? throw new ArgumentNullException(nameof(renderList));
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public BRenderList RenderList { get; }

    public UiSession Session { get; }

    public IUiHost Host { get; }

    /// <summary>
    /// Where the element being drawn can be seen: the clips its ancestors apply to it, intersected. Null while
    /// nothing clips it, and while deferred popups are drawn, which no ancestor clips.
    /// </summary>
    internal BRect? VisibleArea => _clips.Count > 0 ? _clips[^1] : null;

    internal void EnterClip(BRect clip) =>
        _clips.Add(VisibleArea is { } outer ? outer.Intersect(clip) : clip);

    internal void LeaveClip() => _clips.RemoveAt(_clips.Count - 1);

    public void Defer(Action<UiRenderContext> render)
    {
        ArgumentNullException.ThrowIfNull(render);
        _deferredRender.Add(render);
    }

    internal void FlushDeferred()
    {
        for (int index = 0; index < _deferredRender.Count; index++)
            _deferredRender[index](this);

        _deferredRender.Clear();
    }
}
