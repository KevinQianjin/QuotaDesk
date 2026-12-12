using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuotaDesk
{
    internal sealed class RelayFlowStep : Button
    {
        internal static readonly string[] Titles={"準備交接","模型回覆","檔案修訂","本機驗證","處理結果"};
        internal readonly FlowStage Stage;
        private FlowState state;
        private bool selected,unknown;

        internal RelayFlowStep(FlowStage stage)
        {
            Stage=stage;Text=Loc.T(Titles[(int)stage]);Name="FlowStep"+stage;Dock=DockStyle.Fill;
            Font=Ui.Body;Cursor=Cursors.Hand;UseMnemonic=false;Margin=new Padding(2,4,2,6);
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        }
        internal static string StateText(FlowState state)
        {
            switch(state)
            {
                case FlowState.Running:return Loc.T("進行中");
                case FlowState.Done:return Loc.T("已完成");
                case FlowState.Review:return Loc.T("待你確認");
                case FlowState.Failed:return Loc.T("需處理");
                case FlowState.Stopped:return Loc.T("已停止");
                case FlowState.Skipped:return Loc.T("已略過");
                case FlowState.NotRun:return Loc.T("未執行");
                default:return Loc.T("待開始");
            }
        }
        internal void Present(FlowState next,bool picked,bool unavailable)
        {
            state=next;selected=picked;unknown=unavailable;AccessibleName=Text+"，"+(unknown?Loc.T("未記錄"):StateText(state));
            Invalidate();
        }
        internal static Color Tone(FlowState state)
        {
            switch(state)
            {
                case FlowState.Done:return Ui.ColorPair(0x236D61,0x80D6BF);
                case FlowState.Running:return Ui.ColorPair(0x484AB8,0xBCB5FF);
                case FlowState.Failed:return Ui.Error;
                case FlowState.Review:return Ui.Warning;
                default:return Ui.Muted;
            }
        }
        private void Glyph(Graphics g,Rectangle box,Color color)
        {
            var saved=g.Save();g.TranslateTransform(box.Left,box.Top);g.ScaleTransform(box.Width/24f,box.Height/24f);
            using(var pen=new Pen(color,1.65f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            {
                switch(Stage)
                {
                    case FlowStage.Prepare:
                        g.DrawLines(pen,new[]{new Point(5,16),new Point(5,4),new Point(15,4)});
                        g.DrawRectangle(pen,8,7,11,13);g.DrawLine(pen,11,12,16,12);g.DrawLine(pen,11,15,15,15);break;
                    case FlowStage.Model:
                        g.DrawPolygon(pen,new[]{new Point(3,5),new Point(21,5),new Point(21,16),new Point(10,16),new Point(5,20),new Point(5,16),new Point(3,16)});
                        for(int x=7;x<=17;x+=5)g.DrawEllipse(pen,x,10,1,1);break;
                    case FlowStage.Revision:
                        g.DrawLine(pen,4,7,13,7);g.DrawLine(pen,8.5f,3,8.5f,11);g.DrawLine(pen,11,17,20,17);break;
                    case FlowStage.Verify:
                        g.DrawPolygon(pen,new[]{new Point(12,3),new Point(20,6),new Point(19,15),new Point(12,21),new Point(5,15),new Point(4,6)});
                        g.DrawLines(pen,new[]{new Point(8,11),new Point(11,14),new Point(16,9)});break;
                    default:
                        g.DrawLines(pen,new[]{new Point(4,14),new Point(4,20),new Point(20,20),new Point(20,14)});
                        g.DrawLine(pen,12,4,12,15);g.DrawLines(pen,new[]{new Point(8,11),new Point(12,15),new Point(16,11)});break;
                }
            }
            g.Restore(saved);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.Clear(Ui.Page);g.SmoothingMode=SmoothingMode.AntiAlias;
            if(Width<10 || Height<15)return;
            var box=new RectangleF(1,1,Width-3,Height-3);
            var tone=Tone(state);var bg=selected?Ui.ColorPair(0xEFEEFF,0x2D304D):Ui.Card;
            using(var path=Ui.Rounded(box,10))
            using(var fill=new SolidBrush(bg))
            using(var edge=new Pen(selected?Ui.ColorPair(0x7975CF,0xA79EED):Ui.Line,selected?1.7f:1f))
            {g.FillPath(fill,path);g.DrawPath(edge,path);}
            bool narrow=Width<115;
            int size=Math.Min(27,Height/2);
            var glyph=new Rectangle(narrow?(Width-size)/2:9,narrow?4:(Height-size)/2,size,size);
            Glyph(g,glyph,tone);
            int left=narrow?3:glyph.Right+7;
            var first=new Rectangle(left,narrow?glyph.Bottom:Height/2-Ui.Bold.Height,Math.Max(1,Width-left-(narrow?3:5)),Ui.Bold.Height+2);
            var style=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
            if(narrow)style|=TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(g,Text,Ui.Bold,first,Ui.Ink,style);
            var detail=new Rectangle(first.Left,first.Bottom,first.Width,Ui.Small.Height+2);
            TextRenderer.DrawText(g,unknown?Loc.T("未記錄"):StateText(state),Ui.Small,detail,tone,style);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4));
        }
    }
}
