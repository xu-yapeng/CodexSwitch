using System.Windows;
using System.Windows.Input;
using System.Runtime.InteropServices;

namespace CodexSwitch;
partial class Bar
{
    [DllImport("user32.dll",ExactSpelling=true)] static extern nint GetWindowLongPtrW(nint h,int index);
    [DllImport("user32.dll",ExactSpelling=true)] static extern nint SetWindowLongPtrW(nint h,int index,nint value);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    static bool Held(int key)=>(GetAsyncKeyState(key)&0x8000)!=0;
    long nullSince;
    int zoom=100,wheel;
    internal void SetTestScale(int value)=>zoom=value;
    bool dragHeld,moved,adjusting;
    double anchorX,anchorY,dragScale;
    PointI start;
    internal static double FitScale(double hostWidth,int baseWidth,int percent)
    {
        var reserve=baseWidth==339?72:172;
        return Math.Clamp(percent/100d,.70,Math.Max(.70,Math.Min(1.80,(hostWidth-reserve)/baseWidth)));
    }
    internal static Point Constrain(double w,double h,double bw,double bh,double x,double y)
    {
        var top=Math.Clamp(3+y,3,Math.Max(3,h-bh-3));
        double right=top<46?(w<975?66:166):3;
        return new(Math.Clamp((w-bw)/2+x,3,Math.Max(3,w-bw-right)),top);
    }
    static bool Within(FrameworkElement el,Point p)=>p.X>=0&&p.Y>=0&&p.X<el.ActualWidth&&p.Y<el.ActualHeight;
    void DragStart(object sender,MouseButtonEventArgs e)
    {
        if(owner.Working||host==0||dragHeld)return;
        foreach(var el in new FrameworkElement[]{FiveButton,WeekButton})
            if(el.IsVisible&&Within(el,e.GetPosition(el)))return;
        if(Flyout.IsOpen)Flyout.IsOpen=false;
        if(Playfield.IsVisible)
        {
            var p=e.GetPosition(Playfield);
            if(Playfield.IsBot(p)||Playfield.IsBall(p))return;
        }
        e.Handled=true;
        if(!folded&&e.ClickCount>=2){ApplySize(100,true);return;}
        if(!GetCursorPos(out start) || !GetWindowRect(handle,out var barBox))return;
        if(DwmGetWindowAttribute(host,9,out var appBox,16)!=0&&!GetWindowRect(host,out appBox))return;
        dragScale=Math.Max(1,GetDpiForWindow(host)/96d);
        anchorX=(barBox.L-appBox.L-(appBox.R-appBox.L-barBox.R+barBox.L)/2d)/dragScale;
        anchorY=(barBox.T-appBox.T)/dragScale-3;
        dragHeld=true;moved=false;
        CanvasRoot.CaptureMouse();
        watch.Interval=TimeSpan.FromMilliseconds(16);
    }
    void UpdateGesture()
    {
        if(!dragHeld)return;
        if(!GetCursorPos(out var point)){EndGesture();return;}
        double dx=(point.X-start.X)/dragScale,dy=(point.Y-start.Y)/dragScale;
        if(!moved && (Math.Abs(dx)>=3||Math.Abs(dy)>=3))
        {
            moved=true;
            CanvasRoot.Cursor=Cursors.SizeAll;
        }
        if(moved)
        {
            if(!folded&&Math.Abs(anchorX+dx-offset)>.1)Playfield.Sprint(Math.Sign(anchorX+dx-offset));
            offset=anchorX+dx;down=Math.Max(0,anchorY+dy);
        }
        if(!Held(1))EndGesture(true);
    }
    void DragMoveBar(object s,MouseEventArgs e)
    {
        if(!dragHeld)return;
        e.Handled=true;Follow();
    }
    void DragEnd(object s,MouseButtonEventArgs e)
    {
        if(!dragHeld)return;
        e.Handled=true;
        UpdateGesture();EndGesture(true);Follow();
    }
    void EndGesture(bool released=false)
    {
        if(!dragHeld)return;
        dragHeld=false;
        if(CanvasRoot.IsMouseCaptured)CanvasRoot.ReleaseMouseCapture();
        CanvasRoot.ClearValue(CursorProperty);
        Playfield.Sprint(0);
        if(folded && released && !moved){
            SetFolded(false);
            return;
        }
        if(moved)
        {
            if(host!=0 && IsWindowVisible(host)&&!IsIconic(host)&&
               (DwmGetWindowAttribute(host,9,out var box,16)==0||GetWindowRect(host,out box)))
            {
                var width=(box.R-box.L)/dragScale;
                var p=Constrain(width,(box.B-box.T)/dragScale,Width,Height,offset,down);
                offset=p.X-(width-Width)/2;down=p.Y-3;
            }
            Remember();
        }
        moved=false;
    }
    void ApplySize(int value,bool reset=false)
    {
        if(dragHeld||owner.Working)return;
        if(reset){offset=down=0;wheel=0;}
        zoom=Math.Clamp(value,70,180);
        adjusting=true;
        try{Follow();Remember();}
        finally{adjusting=false;}
    }
    void ZoomWheel(object s,MouseWheelEventArgs e)
    {
        e.Handled=true;
        if(dragHeld)return;
        wheel+=e.Delta;
        int steps=wheel/120;
        wheel%=120;
        if(steps!=0)ChangeSize(steps);
    }
    void ChangeSize(int steps)
    {
        int actual=(int)Math.Round(CanvasZoom.ScaleX*100);
        if(steps>0 && actual<zoom)return;
        ApplySize(actual+steps*10);
    }
    internal void PanelZoom(int steps)
    {
        if(steps==0)ApplySize(100,true);else ApplySize(zoom+steps*10);
        if(!IsVisible)SizeFor(1600);
    }
    void PlaceFlyout()=>Flyout.HorizontalOffset=Width-403;
    void CheckPopup(IntPtr popup)
    {
        if(!Flyout.IsOpen||popup==0)return;
        if(Held(27)){Flyout.IsOpen=false;return;}
        if((Held(1)||Held(2))&&GetCursorPos(out var p))
        {
            var hit=WindowFromPoint(p);
            var root=GetAncestor(hit,2);
            if(root!=handle && root!=popup)Flyout.IsOpen=false;
        }
    }
}
