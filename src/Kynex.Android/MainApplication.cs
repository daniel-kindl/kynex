using System;
using Android.App;
using Android.Runtime;
using Avalonia.Android;

namespace Kynex.Android;

[Application]
public sealed class MainApplication(IntPtr handle, JniHandleOwnership ownership)
    : AvaloniaAndroidApplication<App>(handle, ownership);
