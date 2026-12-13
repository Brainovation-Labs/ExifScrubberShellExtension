using System.Runtime.InteropServices;
using ExifScrubber.Core.Application;
using ExifScrubber.ShellExtension.ComServer;
using ExifScrubber.ShellExtension.Interop;

namespace ExifScrubber.ShellExtension.UI;

/// <summary>
/// The error dialog: the summary, the log file path in a read-only field whose right-click menu offers
/// "Copy File Path" and "Copy Directory Path", the stack trace in a scrolling box when debug mode is on, and an OK
/// button. It stays open until the user dismisses it.
/// </summary>
/// <remarks>
/// A plain MessageBox cannot do any of that, and WinForms and WPF are not available to a Native AOT DLL, so this is
/// built directly on Win32. The dialog template is empty (just the frame, caption and font); the controls are
/// created in WM_INITDIALOG, where the summary can be measured and everything laid out in pixels for the
/// monitor's DPI.
/// </remarks>
internal sealed unsafe class ErrorDialog {
  private const string LogFileLabel = "Log file (right-click to copy):";
  private const string CopyFilePathText = "Copy &File Path";
  private const string CopyDirectoryPathText = "Copy &Directory Path";
  private const string FontName = "Segoe UI";
  private const ushort FontPointSize = 9;

  private const int LogFieldId = 100;
  private const int DetailsFieldId = 101;
  private const int CopyFilePathCommand = 1;
  private const int CopyDirectoryPathCommand = 2;

  /// <summary>EndDialog result that means "the dialog failed while setting up"; Show then reports failure.</summary>
  private const int SetupFailed = -1;

  // Layout, in pixels at 96 DPI.
  private const int ClientWidth = 540;
  private const int Margin = 12;
  private const int IconSize = 32;
  private const int Gap = 12;
  private const int LabelGap = 4;
  private const int DetailsHeight = 180;
  private const int ButtonWidth = 88;
  private const int ButtonHeight = 26;

  // The dialog is modal and runs its own message loop on this thread, so the window procedures (static callbacks)
  // find their instance here.
  [ThreadStatic]
  private static ErrorDialog? s_active;

  private readonly ErrorReport _report;
  private nint _dialog;
  private nint _originalLogFieldProc;
  private nint _ownedIcon;

  private ErrorDialog(ErrorReport report) {
    _report = report;
  }

  /// <summary>Shows the dialog and returns when the user closes it. Returns false if it could not be shown.</summary>
  public static bool Show(string title, ErrorReport report) {
    ArgumentNullException.ThrowIfNull(report);
    if (s_active is not null) {
      return false;
    }

    ErrorDialog dialog = new(report);
    nint template = BuildTemplate(title);
    nint previousDpiContext = NativeMethods.SetThreadDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    s_active = dialog;
    try {
      using VisualStylesScope styles = VisualStylesScope.Enter();
      nint result = NativeMethods.DialogBoxIndirectParam(ModuleInfo.Handle, (void*)template, 0, &DialogProc, 0);
      return result is not SetupFailed and not 0;
    } finally {
      s_active = null;
      if (dialog._ownedIcon != 0) {
        _ = NativeMethods.DestroyIcon(dialog._ownedIcon);
      }

      if (previousDpiContext != 0) {
        _ = NativeMethods.SetThreadDpiAwarenessContext(previousDpiContext);
      }

      Marshal.FreeHGlobal(template);
    }
  }

  /// <summary>An in-memory DLGTEMPLATE with no controls: style, caption and font only.</summary>
  private static nint BuildTemplate(string title) {
    List<ushort> words = [];
    void AddDword(uint value) {
      words.Add((ushort)(value & 0xFFFF));
      words.Add((ushort)(value >> 16));
    }

    void AddString(string value) {
      foreach (char c in value) {
        words.Add(c);
      }

      words.Add(0);
    }

    AddDword(NativeMethods.WS_POPUP | NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU
        | NativeMethods.DS_SETFONT | NativeMethods.DS_MODALFRAME | NativeMethods.DS_CENTERMOUSE);
    AddDword(NativeMethods.WS_EX_DLGMODALFRAME | NativeMethods.WS_EX_TOPMOST);
    words.Add(0);   // control count
    words.Add(0);   // x
    words.Add(0);   // y
    words.Add(300); // width in dialog units; replaced once the content is measured
    words.Add(100); // height in dialog units
    words.Add(0);   // no menu
    words.Add(0);   // default dialog class
    AddString(title);
    words.Add(FontPointSize);
    AddString(FontName);

    // AllocHGlobal memory is suitably aligned for the DWORD fields at the start of the template.
    nint memory = Marshal.AllocHGlobal(words.Count * sizeof(ushort));
    CollectionsMarshal.AsSpan(words).CopyTo(new Span<ushort>((void*)memory, words.Count));
    return memory;
  }

  [UnmanagedCallersOnly]
  private static nint DialogProc(nint window, uint message, nint wParam, nint lParam) {
    ErrorDialog? dialog = s_active;
    if (dialog is null) {
      return 0;
    }

    try {
      switch (message) {
        case NativeMethods.WM_INITDIALOG:
          dialog.OnInitDialog(window);
          return 0; // focus was set explicitly
        case NativeMethods.WM_COMMAND:
          int id = (int)(wParam & 0xFFFF);
          if (id is NativeMethods.IDOK or NativeMethods.IDCANCEL) {
            _ = NativeMethods.EndDialog(window, id);
            return 1;
          }

          return 0;
        case NativeMethods.WM_CLOSE:
          _ = NativeMethods.EndDialog(window, NativeMethods.IDCANCEL);
          return 1;
        default:
          return 0;
      }
#pragma warning disable CA1031 // An exception must not unwind through the Win32 dialog manager; the caller falls back to a MessageBox.
    } catch (Exception) {
#pragma warning restore CA1031
      _ = NativeMethods.EndDialog(window, SetupFailed);
      return 1;
    }
  }

  [UnmanagedCallersOnly]
  private static nint LogFieldProc(nint window, uint message, nint wParam, nint lParam) {
    ErrorDialog? dialog = s_active;
    if (dialog is null || dialog._originalLogFieldProc == 0) {
      return NativeMethods.DefWindowProc(window, message, wParam, lParam);
    }

    if (message == NativeMethods.WM_CONTEXTMENU) {
      try {
        dialog.ShowLogFieldMenu(window, lParam);
#pragma warning disable CA1031 // A failed copy is not worth closing the dialog over.
      } catch (Exception) {
#pragma warning restore CA1031
      }

      return 0;
    }

    return NativeMethods.CallWindowProc(dialog._originalLogFieldProc, window, message, wParam, lParam);
  }

  private void OnInitDialog(nint window) {
    _dialog = window;
    uint dpi = NativeMethods.GetDpiForWindow(window);
    int Scale(int pixels) => (int)(pixels * (dpi == 0 ? 96u : dpi) / 96);

    nint font = NativeMethods.SendMessage(window, NativeMethods.WM_GETFONT, 0, 0);
    int margin = Scale(Margin);
    int gap = Scale(Gap);
    int iconSize = Scale(IconSize);
    int clientWidth = Scale(ClientWidth);
    int textLeft = margin + iconSize + gap;
    int textWidth = clientWidth - textLeft - margin;
    int lineHeight = MeasureText(window, font, "Ag", textWidth);

    nint iconControl = CreateControl("STATIC", null, NativeMethods.SS_ICON | NativeMethods.SS_REALSIZECONTROL, 0, margin, margin, iconSize, iconSize, 0, font);
    _ = NativeMethods.SendMessage(iconControl, NativeMethods.STM_SETICON, LoadErrorIcon(iconSize), 0);

    string summary = ToWindowsNewLines(_report.Summary.TrimEnd());
    int summaryHeight = MeasureText(window, font, summary, textWidth);
    _ = CreateControl("STATIC", summary, NativeMethods.SS_LEFT | NativeMethods.SS_NOPREFIX | NativeMethods.SS_EDITCONTROL, 0, textLeft, margin, textWidth, summaryHeight, 0, font);

    int y = margin + Math.Max(iconSize, summaryHeight) + gap;

    if (_report.LogFile is { } logFile) {
      _ = CreateControl("STATIC", LogFileLabel, NativeMethods.SS_LEFT | NativeMethods.SS_NOPREFIX, 0, textLeft, y, textWidth, lineHeight, 0, font);
      y += lineHeight + Scale(LabelGap);

      int fieldHeight = lineHeight + Scale(8);
      nint logField = CreateControl("EDIT", logFile, NativeMethods.ES_AUTOHSCROLL | NativeMethods.ES_READONLY | NativeMethods.WS_TABSTOP,
          NativeMethods.WS_EX_CLIENTEDGE, textLeft, y, textWidth, fieldHeight, LogFieldId, font);
      _originalLogFieldProc = NativeMethods.SetWindowLongPtr(logField, NativeMethods.GWLP_WNDPROC, (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&LogFieldProc);
      y += fieldHeight + gap;
    }

    if (_report.Details is { } details) {
      _ = CreateControl("STATIC", ErrorReport.DetailsCaption, NativeMethods.SS_LEFT | NativeMethods.SS_NOPREFIX, 0, textLeft, y, textWidth, lineHeight, 0, font);
      y += lineHeight + Scale(LabelGap);

      int detailsHeight = Scale(DetailsHeight);
      _ = CreateControl("EDIT", ToWindowsNewLines(details.TrimEnd()),
          NativeMethods.ES_MULTILINE | NativeMethods.ES_READONLY | NativeMethods.ES_AUTOVSCROLL | NativeMethods.ES_AUTOHSCROLL
              | NativeMethods.WS_VSCROLL | NativeMethods.WS_HSCROLL | NativeMethods.WS_TABSTOP,
          NativeMethods.WS_EX_CLIENTEDGE, textLeft, y, textWidth, detailsHeight, DetailsFieldId, font);
      y += detailsHeight + gap;
    }

    int buttonWidth = Scale(ButtonWidth);
    int buttonHeight = Scale(ButtonHeight);
    nint okButton = CreateControl("BUTTON", "OK", NativeMethods.BS_DEFPUSHBUTTON | NativeMethods.WS_TABSTOP | NativeMethods.WS_GROUP, 0,
        clientWidth - margin - buttonWidth, y, buttonWidth, buttonHeight, NativeMethods.IDOK, font);

    ResizeAndCenter(window, clientWidth, y + buttonHeight + margin);
    _ = NativeMethods.SetForegroundWindow(window);
    _ = NativeMethods.SetFocus(okButton);
    _ = NativeMethods.MessageBeep(NativeMethods.MB_ICONERROR);
  }

  private nint CreateControl(string className, string? text, uint style, uint exStyle, int x, int y, int width, int height, int id, nint font) {
    nint control = NativeMethods.CreateWindowEx(exStyle, className, text, NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | style,
        x, y, width, height, _dialog, id, ModuleInfo.Handle, 0);
    if (control == 0) {
      throw new InvalidOperationException($"Could not create the {className} control (error {Marshal.GetLastPInvokeError()}).");
    }

    _ = NativeMethods.SendMessage(control, NativeMethods.WM_SETFONT, font, 0);
    return control;
  }

  private void ShowLogFieldMenu(nint field, nint lParam) {
    string? logFile = _report.LogFile;
    if (logFile is null) {
      return;
    }

    // lParam is the cursor position, or -1 when the menu was opened from the keyboard (Shift+F10 or the menu key).
    int x;
    int y;
    if (lParam == -1) {
      _ = NativeMethods.GetWindowRect(field, out NativeMethods.RECT bounds);
      x = bounds.Left;
      y = bounds.Bottom;
    } else {
      x = (short)(lParam & 0xFFFF);
      y = (short)((lParam >> 16) & 0xFFFF);
    }

    nint menu = NativeMethods.CreatePopupMenu();
    if (menu == 0) {
      return;
    }

    try {
      _ = NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, CopyFilePathCommand, CopyFilePathText);
      _ = NativeMethods.AppendMenu(menu, NativeMethods.MF_STRING, CopyDirectoryPathCommand, CopyDirectoryPathText);
      int command = NativeMethods.TrackPopupMenuEx(menu, NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_NONOTIFY, x, y, _dialog, 0);

      string? text = command switch {
        CopyFilePathCommand => logFile,
        CopyDirectoryPathCommand => Path.GetDirectoryName(logFile),
        _ => null,
      };
      if (text is not null) {
        _ = ClipboardWriter.SetText(_dialog, text);
      }
    } finally {
      _ = NativeMethods.DestroyMenu(menu);
    }
  }

  private static void ResizeAndCenter(nint window, int clientWidth, int clientHeight) {
    _ = NativeMethods.GetWindowRect(window, out NativeMethods.RECT frame);
    _ = NativeMethods.GetClientRect(window, out NativeMethods.RECT client);
    int width = clientWidth + (frame.Width - client.Width);
    int height = clientHeight + (frame.Height - client.Height);

    // DS_CENTERMOUSE put the dialog on the monitor the user clicked on; centre it in that monitor's work area.
    NativeMethods.MONITORINFO monitor = new() { cbSize = (uint)sizeof(NativeMethods.MONITORINFO) };
    int x = frame.Left;
    int y = frame.Top;
    if (NativeMethods.GetMonitorInfo(NativeMethods.MonitorFromWindow(window, NativeMethods.MONITOR_DEFAULTTONEAREST), ref monitor)) {
      NativeMethods.RECT work = monitor.rcWork;
      x = work.Left + Math.Max(0, (work.Width - width) / 2);
      y = work.Top + Math.Max(0, (work.Height - height) / 2);
    }

    _ = NativeMethods.SetWindowPos(window, NativeMethods.HWND_TOPMOST, x, y, width, height, 0);
  }

  private static int MeasureText(nint window, nint font, string text, int width) {
    nint dc = NativeMethods.GetDC(window);
    nint previousFont = NativeMethods.SelectObject(dc, font);
    try {
      NativeMethods.RECT bounds = new() { Right = width };
      _ = NativeMethods.DrawText(dc, text, -1, ref bounds,
          NativeMethods.DT_CALCRECT | NativeMethods.DT_WORDBREAK | NativeMethods.DT_NOPREFIX | NativeMethods.DT_EDITCONTROL | NativeMethods.DT_EXPANDTABS);
      return bounds.Height;
    } finally {
      _ = NativeMethods.SelectObject(dc, previousFont);
      _ = NativeMethods.ReleaseDC(window, dc);
    }
  }

  private nint LoadErrorIcon(int size) {
    try {
      // Common Controls 6 scales the stock icon to the DPI-adjusted size instead of stretching the 32px one.
      // That icon belongs to us and is destroyed when the dialog closes; the LoadIcon fallback is shared.
      if (NativeMethods.LoadIconWithScaleDown(0, NativeMethods.IDI_ERROR, size, size, out nint icon) >= 0 && icon != 0) {
        _ownedIcon = icon;
        return icon;
      }
#pragma warning disable CA1031 // Missing on Common Controls 5 (no visual styles manifest); fall back to the plain icon.
    } catch (Exception) {
#pragma warning restore CA1031
    }

    return NativeMethods.LoadIcon(0, NativeMethods.IDI_ERROR);
  }

  // Edit controls only break lines on CRLF.
  private static string ToWindowsNewLines(string text) => text.ReplaceLineEndings("\r\n");
}
