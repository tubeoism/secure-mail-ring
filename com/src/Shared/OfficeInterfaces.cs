// Office COM interfaces declared locally so that the add-in needs neither Extensibility.dll nor
// office.dll at run time. GUIDs and dispatch ids are the ones published in the Office type
// libraries; only the members the add-in calls are declared, in vtable order.
using System;
using System.Runtime.InteropServices;

namespace SecureMailRing.Interop
{
    public enum ExtConnectMode
    {
        AfterStartup = 0,
        Startup = 1,
        External = 2,
        CommandLine = 3,
    }

    public enum ExtDisconnectMode
    {
        HostShutdown = 0,
        UserClosed = 1,
    }

    [ComImport]
    [Guid("B65AD801-ABAF-11D0-BB8B-00A0C9054228")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IDTExtensibility2
    {
        [DispId(1)]
        void OnConnection(
            [In, MarshalAs(UnmanagedType.IDispatch)] object application,
            [In] ExtConnectMode connectMode,
            [In, MarshalAs(UnmanagedType.IDispatch)] object addInInst,
            [In] ref Array custom);

        [DispId(2)]
        void OnDisconnection([In] ExtDisconnectMode removeMode, [In] ref Array custom);

        [DispId(3)]
        void OnAddInsUpdate([In] ref Array custom);

        [DispId(4)]
        void OnStartupComplete([In] ref Array custom);

        [DispId(5)]
        void OnBeginShutdown([In] ref Array custom);
    }

    [ComImport]
    [Guid("000C0396-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IRibbonExtensibility
    {
        [DispId(1)]
        [return: MarshalAs(UnmanagedType.BStr)]
        string GetCustomUI([In, MarshalAs(UnmanagedType.BStr)] string ribbonId);
    }

    [ComImport]
    [Guid("000C0395-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IRibbonControl
    {
        [DispId(1)]
        string Id { [return: MarshalAs(UnmanagedType.BStr)] get; }

        [DispId(2)]
        object Context { [return: MarshalAs(UnmanagedType.IDispatch)] get; }

        [DispId(3)]
        string Tag { [return: MarshalAs(UnmanagedType.BStr)] get; }
    }

    [ComImport]
    [Guid("000C03A7-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IRibbonUI
    {
        [DispId(1)]
        void Invalidate();

        [DispId(2)]
        void InvalidateControl([In, MarshalAs(UnmanagedType.BStr)] string controlId);
    }
}
