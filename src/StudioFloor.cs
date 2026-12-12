using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace QuotaDesk
{
    // X points right, Y up, Z toward the open front of the studio. All rigs face local +Z.
    internal struct StudioPoint
    {
        internal readonly double X,Y,Z;
        internal StudioPoint(double x,double y,double z){X=x;Y=y;Z=z;}
        internal StudioPoint Add(double x,double y,double z){return new StudioPoint(X+x,Y+y,Z+z);}
        internal StudioPoint Minus(StudioPoint p){return Add(-p.X,-p.Y,-p.Z);}
        internal StudioPoint Times(double k){return new StudioPoint(X*k,Y*k,Z*k);}
        internal double Length {get{return Math.Sqrt(X*X+Y*Y+Z*Z);}}
        internal StudioPoint Unit(){double n=Length;return n>1e-9?Times(1/n):new StudioPoint();}
        internal static StudioPoint Between(StudioPoint a,StudioPoint b,double t){return a.Add((b.X-a.X)*t,(b.Y-a.Y)*t,(b.Z-a.Z)*t);}
    }

    internal struct StudioFrame
    {
        internal readonly StudioPoint Origin;
        internal readonly double Yaw,Sin,Cos;
        internal StudioFrame(StudioPoint o,double yaw){Origin=o;Yaw=yaw;Sin=Math.Sin(yaw);Cos=Math.Cos(yaw);}
        internal StudioPoint At(double x,double y,double z){return Origin.Add(Cos*x+Sin*z,y,-Sin*x+Cos*z);}
        internal StudioFrame Offset(double x,double y,double z){return new StudioFrame(At(x,y,z),Yaw);}
    }

    internal sealed class StudioFloor
    {
        internal readonly StudioFrame[] Seats;
        internal readonly StudioFrame Boss,Cabinet;
        internal readonly double Left,Right;
        internal const double Back=-3.56,Front=4.15,Clearance=.32,ChairTravel=.83,DockOffset=1.25;
        // The seats, tablets, rounded ends and path obstacles follow the same circular centreline.
        internal const double Radius=7.8,DeskOffset=.99,HalfDepth=.48;
        internal readonly double Arc;
        internal StudioFrame AtAngle(double a)
        {
            return new StudioFrame(new StudioPoint(Radius*Math.Sin(a),0,-1.20+Radius*(1-Math.Cos(a))),-a);
        }
        internal StudioFloor(int count)
        {
            Seats=new StudioFrame[count];
            const double pitch=1.485/Radius;
            for(int i=0;i<count;i++)Seats[i]=AtAngle((i-(count-1)*.5)*pitch);
            Arc=(count-1)*pitch*.5+(count==1?.093:.051);
            double reach=Math.Max(.81,Seats[count-1].Origin.X);
            Left=-reach-1.99;Right=reach+3.12;
            Boss=new StudioFrame(new StudioPoint(-reach-1.04,0,2.10),.68);
            Cabinet=new StudioFrame(new StudioPoint(Right-1.04,0,-.10),0);
        }
        internal double TableSpan{get{return 2*((Radius-DeskOffset)*Math.Sin(Arc)+HalfDepth);}}
        internal double BoardWidth{get{return Math.Max(1.89,Math.Min(3.35,(Right-Left)*.315));}}
        internal double BoardX{get{return Right-BoardWidth*.5-.38;}}
        internal double BoardY{get{return 2.23;}}
        internal StudioFrame Home(int seat){return seat<0?Boss:Seats[seat];}
        internal StudioPoint Dock{get{return Cabinet.At(0,0,DockOffset);}}
        private static RectangleF Rect(StudioPoint at,double width,double depth)
        {return new RectangleF((float)(at.X-width/2),(float)(at.Z-depth/2),(float)width,(float)depth);}
        internal List<RectangleF> Barriers(int walker)
        {
            var list=new List<RectangleF>();
            for(int i=-1;i<Seats.Length;i++){
                var f=Home(i);
                list.Add(Rect(f.At(0,0,-.08-(i==walker?ChairTravel:0)),.78,.71));
            }
            list.Add(Rect(new StudioPoint(Left+.49,0,Back+.63),.80,.78));
            list.Add(Rect(Cabinet.At(0,0,.19),1.36,1.26));
            for(int i=0;i<list.Count;i++){var r=list[i];r.Inflate((float)Clearance,(float)Clearance);list[i]=r;}
            // Inflate a swept capsule, then split it into conservative vertical strips.
            // Inflating a square at every sample would close the exit at angled seats.
            SweptDesk(list,Arc*Radius,t=>AtAngle(t/Radius).At(0,0,DeskOffset));
            SweptDesk(list,.63,t=>Boss.At(t,0,DeskOffset));
            return list;
        }
        private static void SweptDesk(List<RectangleF> list,double extent,Func<double,StudioPoint> point)
        {
            const double radius=HalfDepth+Clearance+.006;
            var centers=new List<StudioPoint>();
            int n=(int)Math.Ceiling(extent*2/.066);
            for(int i=0;i<=n;i++)centers.Add(point(extent*(2.0*i/n-1)));
            for(double x=centers[0].X-radius;x<centers[n].X+radius;x+=.122){
                double low=double.MaxValue,high=double.MinValue;
                foreach(var p in centers){
                    double dx=Math.Max(0,Math.Abs(p.X-x-.061)-.061);
                    if(dx>radius)continue;
                    double dz=Math.Sqrt(radius*radius-dx*dx);
                    low=Math.Min(low,p.Z-dz);high=Math.Max(high,p.Z+dz);
                }
                if(low<=high)list.Add(Rect(new StudioPoint(x+.061,0,(low+high)/2),.1221,high-low));
            }
        }
        private static bool Slab(double origin,double delta,double low,double high,ref double enter,ref double leave)
        {
            if(Math.Abs(delta)<.000001)return origin>=low && origin<=high;
            double a=(low-origin)/delta,b=(high-origin)/delta;
            enter=Math.Max(enter,Math.Min(a,b));leave=Math.Min(leave,Math.Max(a,b));return enter<=leave;
        }
        internal static bool Clear(StudioPoint a,StudioPoint b,List<RectangleF> barriers)
        {
            foreach(var r in barriers){
                double enter=0,leave=1;
                if(Slab(a.X,b.X-a.X,r.Left,r.Right,ref enter,ref leave) && Slab(a.Z,b.Z-a.Z,r.Top,r.Bottom,ref enter,ref leave))return false;
            }
            return true;
        }
        // Visibility graph over corners of the furniture after inflation by a person's radius.
        internal List<StudioPoint> Route(int seat)
        {
            var barriers=Barriers(seat);var nodes=new List<StudioPoint>{Home(seat).Origin,Dock};
            foreach(var r in barriers)foreach(double x in new[]{r.Left-.026,r.Right+.026})foreach(double z in new[]{r.Top-.026,r.Bottom+.026}){
                var p=new StudioPoint(x,0,z);
                if(x>Left+Clearance && x<Right-Clearance && z>Back+Clearance && z<Front-Clearance && Clear(p,p,barriers))nodes.Add(p);
            }
            var distance=Enumerable.Repeat(double.PositiveInfinity,nodes.Count).ToArray();distance[0]=0;
            var parent=new int[nodes.Count];var visited=new bool[nodes.Count];
            while(true){
                int best=-1;for(int i=0;i<nodes.Count;i++)if(!visited[i] && (best<0 || distance[i]<distance[best]))best=i;
                if(best<0 || double.IsInfinity(distance[best]))return new List<StudioPoint>();
                if(best==1)break;
                visited[best]=true;
                for(int i=0;i<nodes.Count;i++){
                    double d=distance[best]+nodes[i].Minus(nodes[best]).Length;
                    if(!visited[i] && d<distance[i] && Clear(nodes[best],nodes[i],barriers)){parent[i]=best;distance[i]=d;}
                }
            }
            var path=new List<StudioPoint>();for(int i=1;;i=parent[i]){path.Add(nodes[i]);if(i==0)break;}path.Reverse();return path;
        }
    }

    internal struct StudioPose
    {
        internal StudioPoint Position;
        internal double Yaw,Stand,Chair,Stride,WalkCycle,Drawer,Reach,Placed,Insert,Lower;
        internal bool Folder;
        internal string Action;
        internal static StudioPose Seated(StudioFrame seat,string action){return new StudioPose{Position=seat.Origin,Yaw=seat.Yaw,Action=action};}
    }

    internal sealed class StudioTrip
    {
        private sealed class Beat
        {
            internal string Action;
            internal double Start,Duration,FromYaw,ToYaw,Walked;
            internal StudioPoint From,To;
            internal bool Outbound;
        }
        private readonly List<Beat> beats=new List<Beat>();
        private StudioPoint position;
        private double yaw,distance;
        internal double Duration{get;private set;}
        internal static double Angle(double a){return Math.Atan2(Math.Sin(a),Math.Cos(a));}
        internal StudioTrip(StudioFrame home,List<StudioPoint> path)
        {
            if(path.Count<2)throw new ArgumentException("No walkable route.");
            position=home.Origin;yaw=home.Yaw;
            Hold("打字",1.1,true);Hold("起身",.85,true);Walk(path,true);
            Turn(Math.PI,true);Hold("開櫃",.63,true);Hold("放入檔案",.84,true);Hold("關櫃",.56,false);
            var back=new List<StudioPoint>(path);back.Reverse();Walk(back,false);
            Turn(home.Yaw,false);Hold("入座",.85,false);Hold("打字",.90,false);
        }
        private void Add(string action,double seconds,StudioPoint end,double target,bool outbound)
        {
            beats.Add(new Beat{Action=action,Start=Duration,Duration=seconds,From=position,To=end,FromYaw=yaw,ToYaw=target,Walked=distance,Outbound=outbound});
            Duration+=seconds;distance+=end.Minus(position).Length;position=end;yaw=target;
        }
        private void Hold(string action,double seconds,bool outbound){Add(action,seconds,position,yaw,outbound);}
        private void Turn(double target,bool outbound)
        {
            double change=Angle(target-yaw);if(Math.Abs(change)<.015){yaw=target;return;}
            Add("轉身",.15+Math.Abs(change)*.24,position,yaw+change,outbound);
        }
        private void Walk(List<StudioPoint> path,bool outbound)
        {
            for(int i=1;i<path.Count;i++){
                var end=path[i];var v=end.Minus(position);Turn(Math.Atan2(v.X,v.Z),outbound);
                Add("步行",v.Length/1.45,end,yaw,outbound);
            }
        }
        private static double Ease(double t){return t*t*(3-2*t);}
        internal StudioPose Sample(double seconds)
        {
            var b=beats[beats.Count-1];
            foreach(var candidate in beats)if(seconds<candidate.Start+candidate.Duration){b=candidate;break;}
            double u=Math.Max(0,Math.Min(1,(seconds-b.Start)/b.Duration)),s=Ease(u);
            var p=new StudioPose{Action=b.Action,Position=StudioPoint.Between(b.From,b.To,u),Yaw=b.FromYaw+(b.ToYaw-b.FromYaw)*s,Stand=1,Chair=1,
                Folder=b.Outbound,Placed=b.Outbound?0:1};
            switch(b.Action){
                case "打字":p.Stand=p.Chair=0;p.Folder=false;break;
                case "起身":p.Stand=s;p.Chair=Ease(Math.Min(1,u*1.30));p.Folder=u>.72;break;
                case "入座":p.Stand=1-s;p.Chair=1-Ease(Math.Max(0,(u-.18)/.82));break;
                case "步行":p.WalkCycle=(b.Walked+b.To.Minus(b.From).Length*u)*1.56;p.Stride=Math.Sin(p.WalkCycle*Math.PI*2)*Math.Min(1,Math.Min(u,1-u)*b.Duration*11);break;
                case "開櫃":p.Reach=Ease(Math.Min(1,u/.37));p.Drawer=Ease(Math.Max(0,(u-.30)/.70));break;
                case "放入檔案":
                    p.Drawer=p.Reach=1;p.Insert=Ease(Math.Min(1,u/.52));p.Lower=Ease(Math.Max(0,Math.Min(1,(u-.46)/.30)));
                    p.Folder=u<.76;p.Placed=p.Folder?0:1;
                    if(u>.76)p.Insert=1-Ease((u-.76)/.24);break;
                case "關櫃":p.Drawer=1-Ease(Math.Min(1,u/.70));p.Reach=1-Ease(Math.Max(0,(u-.68)/.32));break;
            }
            return p;
        }
    }
}
