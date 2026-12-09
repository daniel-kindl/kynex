using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Platform;

namespace Kynex.App.Views;

/// <summary>
/// Makes its child shorter by the part of it that the keyboard covers, so the bottom action stays above the keyboard
/// (AC-056). Android draws the app edge to edge, so soft input AdjustResize does not resize the view.
/// </summary>
/// <remarks>
/// It does the work of <see cref="InputPaneAwareDecorator"/> with the Resize behavior, and it animates only an animation
/// with a duration. When Android closes the keyboard with the predictive back animation, for example with the back button
/// while the keyboard shows, Avalonia 12.2.1 gives the duration as -1 ms. The decorator of Avalonia then makes a transition
/// with that duration, and the space of the keyboard stays. Here the space goes at once. A closed keyboard takes no space.
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Decorator brings its levels from Avalonia. The space adds no level of its own.")]
public sealed partial class KeyboardSpace : Decorator
{
    private IInputPane? _inputPane;

    static KeyboardSpace()
    {
        AffectsMeasure<KeyboardSpace>(CoveredProperty);
    }

    /// <summary>Gets or sets the height that the keyboard covers. A transition moves it with the keyboard animation.</summary>
    [GeneratedStyledProperty]
    internal partial double Covered { get; set; }

    /// <summary>Reads the keyboard and sets the space that it covers.</summary>
    /// <param name="state">The state of the keyboard.</param>
    /// <param name="occluded">The part of the top level that the keyboard covers.</param>
    /// <param name="duration">The time of the keyboard animation. Zero or less gives no animation.</param>
    /// <param name="easing">The easing of the keyboard animation, or null for a linear one.</param>
    internal void Refresh(InputPaneState state, Rect occluded, TimeSpan duration, IEasing? easing)
    {
        double covered = 0d;
        if (state == InputPaneState.Open && VisualRoot is Visual root)
        {
            Rect own = new Rect(Bounds.Size).TransformToAABB(this.TransformToVisual(root) ?? Matrix.Identity);
            covered = occluded.Intersect(own).Height;
        }

        Transitions = duration > TimeSpan.Zero
            ? [new DoubleTransition { Property = CoveredProperty, Duration = duration, Easing = easing as Easing ?? new LinearEasing() }]
            : null;
        Covered = covered;
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        SetCurrentValue(PaddingProperty, new Thickness(0, 0, 0, Covered));
        return base.MeasureOverride(availableSize);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _inputPane = TopLevel.GetTopLevel(this)?.InputPane;
        _inputPane?.StateChanged += OnStateChanged;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _inputPane?.StateChanged -= OnStateChanged;
        _inputPane = null;
        Transitions = null;
        Covered = 0d;
    }

    private void OnStateChanged(object? sender, InputPaneStateEventArgs e)
    {
        if (_inputPane is { } pane)
        {
            Refresh(pane.State, pane.OccludedRect, e.AnimationDuration, e.Easing);
        }
    }
}
