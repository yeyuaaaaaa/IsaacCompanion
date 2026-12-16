using System;
using System.Drawing;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class CompactToolTips
{
    const TextFormatFlags Wrap=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    internal static Size Measure(Graphics graphics,string text,Font font,int maxWidth)
    {
        maxWidth=Math.Max(1,maxWidth);
        var measured=TextRenderer.MeasureText(graphics,text,font,new Size(maxWidth,Int32.MaxValue),Wrap);
        return new Size(Math.Min(maxWidth,measured.Width)+18,measured.Height+16);
    }
    delegate bool WindowVisitor(IntPtr window,IntPtr parameter);
    [StructLayout(LayoutKind.Sequential)] struct NativeBounds {public int Left,Top,Right,Bottom;}
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,WindowVisitor visitor,IntPtr parameter);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder name,int count);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out NativeBounds bounds);
    // Read only geometry of this UI thread's independent native tooltip windows.
    public static bool PointerOverTooltip(Point pointer)
    {
        bool found=false;
        EnumThreadWindows(GetCurrentThreadId(),delegate(IntPtr window,IntPtr parameter){
            if(!IsWindowVisible(window))return true;
            var name=new StringBuilder(64);GetClassName(window,name,name.Capacity);
            if(name.ToString()!="tooltips_class32")return true;
            NativeBounds bounds;
            if(GetWindowRect(window,out bounds)&&Rectangle.FromLTRB(bounds.Left,bounds.Top,bounds.Right,bounds.Bottom).Contains(pointer)){found=true;return false;}
            return true;
        },IntPtr.Zero);
        return found;
    }
    internal static Size MeasureWithin(Graphics graphics,string text,Font font,Size workingSize)
    {
        int width=Math.Max(1,workingSize.Width),height=Math.Max(1,workingSize.Height);
        int desired=(int)Math.Round(400*graphics.DpiX/96);
        var measured=Measure(graphics,text,font,Math.Max(1,Math.Min(desired,width-18)));
        return new Size(Math.Min(width,measured.Width),Math.Min(height,measured.Height));
    }
    internal static Rectangle Place(Rectangle anchor,Size requested,Rectangle workingArea)
    {
        int width=Math.Max(1,Math.Min(requested.Width,Math.Max(1,workingArea.Width)));
        int height=Math.Max(1,Math.Min(requested.Height,Math.Max(1,workingArea.Height)));
        int x=Math.Max(workingArea.Left,Math.Min(anchor.Left,workingArea.Right-width));
        int below=anchor.Bottom+6,above=anchor.Top-height-6;
        int y=below+height<=workingArea.Bottom?below:above>=workingArea.Top?above:Math.Max(workingArea.Top,Math.Min(below,workingArea.Bottom-height));
        y=Math.Max(workingArea.Top,Math.Min(y,workingArea.Bottom-height));
        return new Rectangle(x,y,width,height);
    }
    [DllImport("user32.dll")] static extern IntPtr WindowFromDC(IntPtr dc);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    [StructLayout(LayoutKind.Sequential)] struct WindowPosition
    {public IntPtr Window,After;public int X,Y,Width,Height;public uint Flags;}
    // This hook moves only the tooltip HWND; it never activates or moves the panel/game.
    sealed class AnchoredTipWindow : NativeWindow,IDisposable
    {
        readonly Func<Rectangle> anchor;
        public AnchoredTipWindow(Func<Rectangle> value){anchor=value;}
        Rectangle Fit(Size size){var item=anchor();return Place(item,size,Screen.FromRectangle(item).WorkingArea);}
        public void Observe(Graphics graphics)
        {
            IntPtr dc=graphics.GetHdc(),window;
            try{window=WindowFromDC(dc);}finally{graphics.ReleaseHdc(dc);}
            var name=new StringBuilder(64);
            if(window!=IntPtr.Zero)GetClassName(window,name,name.Capacity);
            // Some themes draw through a memory DC; resolve the visible tip on this UI thread.
            if(name.ToString()!="tooltips_class32")
            {
                window=IntPtr.Zero;
                EnumThreadWindows(GetCurrentThreadId(),delegate(IntPtr candidate,IntPtr parameter){
                    if(!IsWindowVisible(candidate))return true;
                    var candidateName=new StringBuilder(64);GetClassName(candidate,candidateName,candidateName.Capacity);
                    if(candidateName.ToString()!="tooltips_class32")return true;
                    window=candidate;return false;
                },IntPtr.Zero);
            }
            if(window==IntPtr.Zero)return;
            if(Handle!=window){if(Handle!=IntPtr.Zero)ReleaseHandle();AssignHandle(window);}
            NativeBounds current;
            if(!GetWindowRect(window,out current))return;
            var bounds=Fit(new Size(current.Right-current.Left,current.Bottom-current.Top));
            if(current.Left!=bounds.Left||current.Top!=bounds.Top||current.Right-current.Left!=bounds.Width||current.Bottom-current.Top!=bounds.Height)
                SetWindowPos(window,IntPtr.Zero,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x0004|0x0010);
        }
        protected override void WndProc(ref Message message)
        {
            if(message.Msg==0x0046&&message.LParam!=IntPtr.Zero)
            {
                var position=(WindowPosition)Marshal.PtrToStructure(message.LParam,typeof(WindowPosition));
                NativeBounds current;
                if((position.Flags&0x0001)!=0&&GetWindowRect(Handle,out current))
                {position.Width=current.Right-current.Left;position.Height=current.Bottom-current.Top;}
                var bounds=Fit(new Size(position.Width,position.Height));
                position.X=bounds.X;position.Y=bounds.Y;position.Width=bounds.Width;position.Height=bounds.Height;
                position.Flags=(position.Flags&~0x0003u)|0x0010u;
                Marshal.StructureToPtr(position,message.LParam,false);
            }
            base.WndProc(ref message);
        }
        public void Dispose(){ReleaseHandle();}
    }
    public static void Configure(ToolTip tips){Configure(tips,null);}
    public static void Configure(ToolTip tips,Func<Rectangle> anchor)
    {
        tips.ShowAlways=true;tips.InitialDelay=250;tips.ReshowDelay=100;tips.AutoPopDelay=15000;
        // Tooltip HWNDs are separate from the form and keep their own full opacity.
        tips.OwnerDraw=true;tips.BackColor=DungeonTheme.Surface;tips.ForeColor=DungeonTheme.Linen;
        Font font=DungeonTheme.LabelType;
        var anchored=anchor==null?null:new AnchoredTipWindow(anchor);
        tips.Disposed+=delegate{if(anchored!=null)anchored.Dispose();};
        tips.Popup+=delegate(object sender,PopupEventArgs e)
        {
            var control=e.AssociatedControl;if(control==null)return;
            font=control.Font;
            using(var graphics=control.CreateGraphics())
            {
                var area=Screen.FromRectangle(anchor==null?control.RectangleToScreen(control.ClientRectangle):anchor()).WorkingArea;
                e.ToolTipSize=MeasureWithin(graphics,tips.GetToolTip(control),font,area.Size);
            }
        };
        tips.Draw+=delegate(object sender,DrawToolTipEventArgs e)
        {
            if(anchored!=null)anchored.Observe(e.Graphics);
            using(var fill=new SolidBrush(DungeonTheme.Surface))e.Graphics.FillRectangle(fill,e.Bounds);
            using(var border=new Pen(DungeonTheme.Edge))e.Graphics.DrawRectangle(border,0,0,e.Bounds.Width-1,e.Bounds.Height-1);
            TextRenderer.DrawText(e.Graphics,e.ToolTipText,font,new Rectangle(9,8,Math.Max(1,e.Bounds.Width-18),Math.Max(1,e.Bounds.Height-16)),DungeonTheme.Linen,Wrap);
        };
    }
}
