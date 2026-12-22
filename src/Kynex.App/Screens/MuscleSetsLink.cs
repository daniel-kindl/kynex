using System;
using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>The button of History that opens the sets per muscle. It is its own item, so the focus can return to it.</summary>
/// <param name="open">Opens the page.</param>
internal sealed class MuscleSetsLink(Func<Task> open)
{
    /// <summary>Gets the command that opens the page.</summary>
    public AsyncCommand OpenCommand { get; } = new(open);
}
