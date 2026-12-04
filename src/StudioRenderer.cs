using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace QuotaDesk
{
    internal sealed class StudioMesh
    {
        internal sealed class Vertex
        {
            internal StudioPoint Point,Normal;
            internal Vertex(StudioPoint p,StudioPoint n){Point=p;Normal=n.Unit();}
        }
        internal readonly List<Vertex> Vertices=new List<Vertex>();
        internal readonly List<int> Faces=new List<int>();
        private void Rings(int rings,int steps,Func<int,int,Vertex> at)
        {
            for(int j=0;j<rings;j++)for(int i=0;i<steps;i++)Vertices.Add(at(j,i));
            for(int j=0;j<rings-1;j++)for(int i=0;i<steps;i++){
                int a=j*steps+i,b=j*steps+(i+1)%steps,c=b+steps,d=a+steps;
                Faces.AddRange(new[]{a,b,c,a,c,d});
            }
        }
        internal static StudioMesh Globe(int steps,int rows)
        {
            var m=new StudioMesh();m.Rings(rows+1,steps,(j,i)=>{
                double a=i*Math.PI*2/steps,b=j*Math.PI/rows-Math.PI/2;
                var n=new StudioPoint(Math.Cos(a)*Math.Cos(b),Math.Sin(b),Math.Sin(a)*Math.Cos(b));
                return new Vertex(n.Times(.5),n);
            });return m;
        }
        internal static StudioMesh HairCap()
        {
            var m=new StudioMesh();const int rows=8,steps=28;
            m.Rings(rows+1,steps,(j,i)=>{
                double t=i*2*Math.PI/steps,front=Math.Sin(t);
                double edge=-.16+.80*front+.08*Math.Sin(t*3+.4);
                double lat=edge+(Math.PI/2-edge)*Math.Max(0,j-1)/(rows-1);
                double radius=j==0?.92:1;
                var n=new StudioPoint(Math.Cos(t)*Math.Cos(lat),Math.Sin(lat),front*Math.Cos(lat));
                return new Vertex(new StudioPoint(n.X*.5*radius,n.Y*.5*radius,n.Z*.5*radius),n);
            });return m;
        }
        internal static StudioMesh Jacket()
        {
            var m=new StudioMesh();double[] y={-.5,-.5,-.42,-.10,.22,.33,.43,.49};
            double[] width={.02,.44,.46,.47,.50,.48,.33,.13},depth={.02,.41,.45,.48,.50,.45,.32,.14};
            m.Rings(y.Length,20,(j,i)=>{
                double t=i*Math.PI/10,c=Math.Cos(t),s=Math.Sin(t);
                // Tailored hem, full shoulders and raised collar, tilted toward the keyboard at the top.
                return new Vertex(new StudioPoint(c*width[j],y[j],s*depth[j]+.12*(y[j]+.5)),
                    new StudioPoint(c,j==0?-1:j<3?-.20:j>=6?.55:0,s));
            });return m;
        }
        internal static StudioMesh Solid(bool round,double taper)
        {
            var m=new StudioMesh();int corners=round?16:4,steps=corners*2;
            // Duplicate the edge normals for planar sides. The upper and lower rings bevel every edge.
            m.Rings(6,steps,(j,i)=>{
                int k=(i+1)/2%corners;double x,z,nx,nz;
                if(round){double a=2*Math.PI*k/corners;x=.5*Math.Cos(a);z=.5*Math.Sin(a);nx=2*x;nz=2*z;}
                else{
                    x=(k==0 || k==3)?-.5:.5;z=k<2?-.5:.5;
                    int edge=i/2;nx=edge==1?1:edge==3?-1:0;nz=edge==0?-1:edge==2?1:0;
                }
                double scale=j==0 || j==5?0:j==1 || j==4?.94:1;
                double y=j<2?-.5:j==2?-.46:j==3?.46:.5;
                scale*=1+(taper-1)*(y+.5);
                bool cap=j<2 || j>3;
                return new Vertex(new StudioPoint(x*scale,y,z*scale),cap?new StudioPoint(0,j<2?-1:1,0):new StudioPoint(nx,0,nz));
            });return m;
        }
    }

    // One orthographic camera and one depth value per pixel for furniture, people, props and picking.
    internal sealed class StudioRenderer : IDisposable
    {
        private struct ScreenVertex {internal float X,Y,Z,Light;}
        private static readonly StudioMesh Block=StudioMesh.Solid(false,1),Tube=StudioMesh.Solid(true,1),Sleeve=StudioMesh.Solid(true,.76);
        private static readonly StudioMesh Hair=StudioMesh.HairCap(),Tailored=StudioMesh.Jacket();
        private static readonly StudioMesh Ball=StudioMesh.Globe(16,10),Detail=StudioMesh.Globe(10,6);
        private ScreenVertex[] vertices=new ScreenVertex[200];
        private readonly int width,height;
        private readonly int[] colors,selection,baseColors,baseSelection;
        private readonly float[] depth,baseDepth;
        private readonly Bitmap image;
        private double sin,cos,tilt,rise,scale,offsetX,offsetY;
        internal int ObjectId;
        internal const int Scenery=-9;
        internal StudioRenderer(int w,int h,StudioFloor floor,double yaw,double pitch,double zoom,bool focus=false)
        {
            width=w;height=h;SetView(floor,yaw,pitch,zoom,focus);
            colors=new int[w*h];baseColors=new int[w*h];selection=new int[w*h];baseSelection=new int[w*h];depth=new float[w*h];baseDepth=new float[w*h];
            image=new Bitmap(w,h,PixelFormat.Format32bppRgb);
        }
        internal void SetView(StudioFloor floor,double yaw,double pitch,double zoom,bool focus)
        {
            int w=width,h=height;sin=Math.Sin(yaw);cos=Math.Cos(yaw);tilt=Math.Sin(pitch);rise=Math.Cos(pitch);
            double xmin=999,xmax=-999,ymin=999,ymax=-999;
            double left=focus?floor.Seats[0].Origin.X-1.03:floor.Left,right=focus?floor.Cabinet.Origin.X+.78:floor.Right;
            double back=focus?-2.37:StudioFloor.Back,front=focus?(floor.Seats.Length==1?.85:2.37):StudioFloor.Front;
            foreach(double x in new[]{left,right})foreach(double z in new[]{back,front})
                foreach(double y in new[]{focus?0:-.22,focus?1.76:z==StudioFloor.Back?2.72:1.40}){
                    double sx=x*cos-z*sin,sy=(x*sin+z*cos)*tilt-y*rise;
                    xmin=Math.Min(xmin,sx);xmax=Math.Max(xmax,sx);ymin=Math.Min(ymin,sy);ymax=Math.Max(ymax,sy);
                }
            double pad=Math.Min(h*.09,40);
            scale=Math.Min((w-12)/Math.Max(1,xmax-xmin),(h-pad-12)/Math.Max(1,ymax-ymin))*zoom;
            offsetX=w*.5-(xmax+xmin)*.5*scale;offsetY=(h+pad)*.5-(ymax+ymin)*.5*scale;
        }
        internal void PortraitView()
        {
            scale=Math.Min(width*.96,height*1.29);offsetX=width*.50;offsetY=height*.51+scale*1.13*rise;
        }
        internal static Color ColorOf(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
        private ScreenVertex Project(StudioPoint p)
        {
            double d=p.X*sin+p.Z*cos;
            return new ScreenVertex{X=(float)(offsetX+(p.X*cos-p.Z*sin)*scale),Y=(float)(offsetY+(d*tilt-p.Y*rise)*scale),Z=(float)(d*rise+p.Y*tilt)};
        }
        internal PointF Point(StudioPoint p){var s=Project(p);return new PointF(s.X,s.Y);}
        internal int Pick(int x,int y){return x>=0 && y>=0 && x<width && y<height?selection[y*width+x]:Scenery;}
        internal void Clear(bool dark)
        {
            ObjectId=Scenery;int a=dark?0x19262b:0xe6eeee,b=dark?0x273438:0xf8efdf;
            for(int y=0,id=0;y<height;y++){
                double t=(double)y/height;int col=Blend(a,b,t);
                for(int x=0;x<width;x++,id++){colors[id]=col;depth[id]=float.MinValue;selection[id]=Scenery;}
            }
        }
        internal static int Blend(int a,int b,double t)
        {
            int r=(int)(((a>>16)&255)*(1-t)+((b>>16)&255)*t);
            int g=(int)(((a>>8)&255)*(1-t)+((b>>8)&255)*t);
            return (r<<16)|(g<<8)|(int)((a&255)*(1-t)+(b&255)*t);
        }
        internal void SaveRoom(){Array.Copy(colors,baseColors,colors.Length);Array.Copy(depth,baseDepth,depth.Length);Array.Copy(selection,baseSelection,selection.Length);}
        internal void BeginFrame(){Array.Copy(baseColors,colors,colors.Length);Array.Copy(baseDepth,depth,depth.Length);Array.Copy(baseSelection,selection,selection.Length);}
        internal Bitmap Image()
        {
            var bits=image.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            try{Marshal.Copy(colors,0,bits.Scan0,colors.Length);}finally{image.UnlockBits(bits);}return image;
        }
        internal void Box(StudioFrame f,double x,double y,double z,double w,double h,double d,int color){Shape(Block,f,x,y,z,w,h,d,color);}
        internal void Oval(StudioFrame f,double x,double y,double z,double w,double h,double d,int color)
        {Shape(Math.Max(w,Math.Max(h,d))*scale>15?Ball:Detail,f,x,y,z,w,h,d,color);}
        internal void Cylinder(StudioFrame f,double x,double y,double z,double w,double h,double d,int color){Shape(Tube,f,x,y,z,w,h,d,color);}
        internal void HairShell(StudioFrame f,int color){Shape(Hair,f,0,.012,-.005,.389,.454,.364,color);}
        internal void Coat(StudioFrame f,double hip,int color){Shape(Tailored,f,0,hip+.172,-.010,.436,.447,.299,color);}
        private void Shape(StudioMesh m,StudioFrame f,double x,double y,double z,double w,double h,double d,int color)
        {
            Mesh(m,f.At(x,y,z),new StudioPoint(f.Cos,0,-f.Sin),new StudioPoint(0,1,0),new StudioPoint(f.Sin,0,f.Cos),w,h,d,color);
        }
        private static StudioPoint Cross(StudioPoint a,StudioPoint b){return new StudioPoint(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X);}
        internal void Link(StudioPoint a,StudioPoint b,double diameter,double thick,int color,bool tapered)
        {
            var delta=b.Minus(a);double length=delta.Length;if(length<.00001)return;
            var up=delta.Times(1/length);var side=Cross(up,Math.Abs(up.Z)<.88?new StudioPoint(0,0,1):new StudioPoint(0,1,0)).Unit();
            Mesh(tapered?Sleeve:Tube,StudioPoint.Between(a,b,.5),side,up,Cross(side,up),diameter,length,thick,color);
        }
        internal void Leaf(StudioPoint a,StudioPoint b,double width,double thickness,int color)
        {
            var v=b.Minus(a);var up=v.Unit();var side=Cross(up,new StudioPoint(0,1,0)).Unit();
            Mesh(Ball,StudioPoint.Between(a,b,.5),side,up,Cross(side,up),width,v.Length,thickness,color);
        }
        internal void Shadow(StudioFrame f,double x,double z,double w,double d,double strength)
        {
            var a=Project(f.At(x,.023,z));var b=Project(f.At(x+w/2,.023,z));var c=Project(f.At(x,.023,z+d/2));
            float bx=b.X-a.X,by=b.Y-a.Y,cx=c.X-a.X,cy=c.Y-a.Y,det=bx*cy-by*cx;
            if(Math.Abs(det)<.01)return;
            int dx=(int)Math.Ceiling(Math.Abs(bx)+Math.Abs(cx)),dy=(int)Math.Ceiling(Math.Abs(by)+Math.Abs(cy));
            int x0=Math.Max(0,(int)a.X-dx),x1=Math.Min(width-1,(int)a.X+dx),y0=Math.Max(0,(int)a.Y-dy),y1=Math.Min(height-1,(int)a.Y+dy);
            for(int j=y0;j<=y1;j++)for(int i=x0;i<=x1;i++){
                float px=i+.5f-a.X,py=j+.5f-a.Y,u=(px*cy-py*cx)/det,v=(py*bx-px*by)/det;
                double falloff=1-u*u-v*v;if(falloff<=0)continue;
                int id=j*width+i;float test=a.Z+(b.Z-a.Z)*u+(c.Z-a.Z)*v;
                if(test>=depth[id])colors[id]=Blend(colors[id],0x514e43,falloff*falloff*strength);
            }
        }
        private void Mesh(StudioMesh m,StudioPoint origin,StudioPoint right,StudioPoint up,StudioPoint forward,double w,double h,double d,int color)
        {
            var o=Project(origin);
            double bound=Math.Max(w+h+d,.02)*scale*.53+2;
            if(o.X+bound<0 || o.Y+bound<0 || o.X-bound>=width || o.Y-bound>=height)return;
            // Transform camera and light into local axes once per mesh.
            var sx=Project(origin.Add(right.X,right.Y,right.Z));var sy=Project(origin.Add(up.X,up.Y,up.Z));var sz=Project(origin.Add(forward.X,forward.Y,forward.Z));
            float xx=(float)((sx.X-o.X)*w),xy=(float)((sx.Y-o.Y)*w),xz=(float)((sx.Z-o.Z)*w);
            float yx=(float)((sy.X-o.X)*h),yy=(float)((sy.Y-o.Y)*h),yz=(float)((sy.Z-o.Z)*h);
            float zx=(float)((sz.X-o.X)*d),zy=(float)((sz.Y-o.Y)*d),zz=(float)((sz.Z-o.Z)*d);
            double lx=Light(right),ly=Light(up),lz=Light(forward);
            double fx=.72*right.X-.63*right.Z,fy=.72*up.X-.63*up.Z,fz=.72*forward.X-.63*forward.Z;
            if(vertices.Length<m.Vertices.Count)Array.Resize(ref vertices,m.Vertices.Count);
            for(int i=0;i<m.Vertices.Count;i++){
                var v=m.Vertices[i];var p=v.Point;var n=v.Normal;
                vertices[i]=new ScreenVertex{X=(float)(o.X+p.X*xx+p.Y*yx+p.Z*zx),Y=(float)(o.Y+p.X*xy+p.Y*yy+p.Z*zy),
                    Z=(float)(o.Z+p.X*xz+p.Y*yz+p.Z*zz),Light=(float)(.77+.26*(n.X*lx+n.Y*ly+n.Z*lz)+.11*Math.Max(0,n.X*fx+n.Y*fy+n.Z*fz))};
            }
            for(int i=0;i<m.Faces.Count;i+=3)Triangle(vertices[m.Faces[i]],vertices[m.Faces[i+1]],vertices[m.Faces[i+2]],color);
        }
        private static double Light(StudioPoint n){return -.40*n.X+.83*n.Y+.42*n.Z;}
        private void Triangle(ScreenVertex a,ScreenVertex b,ScreenVertex c,int color)
        {
            float bx=b.X-a.X,by=b.Y-a.Y,cx=c.X-a.X,cy=c.Y-a.Y,det=bx*cy-by*cx;
            if(Math.Abs(det)<.024f)return;
            int left=Math.Max(0,(int)Math.Ceiling(Math.Min(a.X,Math.Min(b.X,c.X))-.5f)),right=Math.Min(width-1,(int)Math.Floor(Math.Max(a.X,Math.Max(b.X,c.X))-.5f));
            int top=Math.Max(0,(int)Math.Ceiling(Math.Min(a.Y,Math.Min(b.Y,c.Y))-.5f)),bottom=Math.Min(height-1,(int)Math.Floor(Math.Max(a.Y,Math.Max(b.Y,c.Y))-.5f));
            if(left>right || top>bottom)return;
            float ux=cy/det,uy=-cx/det,vx=-by/det,vy=bx/det,dz1=b.Z-a.Z,dz2=c.Z-a.Z,dl1=b.Light-a.Light,dl2=c.Light-a.Light;
            int red=(color>>16)&255,green=(color>>8)&255,blue=color&255;
            for(int y=top;y<=bottom;y++){
                float u=(left+.5f-a.X)*ux+(y+.5f-a.Y)*uy,v=(left+.5f-a.X)*vx+(y+.5f-a.Y)*vy;
                for(int x=left,id=y*width+left;x<=right;x++,id++,u+=ux,v+=vx){
                    if(u<-.0001f || v<-.0001f || u+v>1.0001f)continue;
                    float z=a.Z+u*dz1+v*dz2;if(z<=depth[id])continue;
                    float l=a.Light+u*dl1+v*dl2;
                    colors[id]=(Math.Min(255,(int)(red*l))<<16)|(Math.Min(255,(int)(green*l))<<8)|Math.Min(255,(int)(blue*l));
                    depth[id]=z;selection[id]=ObjectId;
                }
            }
        }
        internal void FloorPatch(double x0,double x1,double z0,double z1,double y,int color)
        {
            var a=Project(new StudioPoint(x0,y,z0));var b=Project(new StudioPoint(x1,y,z0));
            var c=Project(new StudioPoint(x1,y,z1));var d=Project(new StudioPoint(x0,y,z1));
            a.Light=b.Light=c.Light=d.Light=.985f;
            Triangle(a,b,c,color);Triangle(a,c,d,color);
        }
        internal void Panel(StudioPoint upperLeft,StudioPoint upperRight,StudioPoint lowerLeft,Bitmap bitmap)
        {
            var a=Project(upperLeft);var b=Project(upperRight);var c=Project(lowerLeft);
            float bx=b.X-a.X,by=b.Y-a.Y,cx=c.X-a.X,cy=c.Y-a.Y,det=bx*cy-by*cx;
            if(det<.05)return;
            int left=Math.Max(0,(int)Math.Floor(Math.Min(a.X,Math.Min(b.X,Math.Min(c.X,b.X+cx))))),right=Math.Min(width-1,(int)Math.Ceiling(Math.Max(a.X,Math.Max(b.X,Math.Max(c.X,b.X+cx)))));
            int top=Math.Max(0,(int)Math.Floor(Math.Min(a.Y,Math.Min(b.Y,Math.Min(c.Y,b.Y+cy))))),bottom=Math.Min(height-1,(int)Math.Ceiling(Math.Max(a.Y,Math.Max(b.Y,Math.Max(c.Y,b.Y+cy)))));
            var data=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            int tw=bitmap.Width,th=bitmap.Height;var pixels=new int[tw*th];try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{bitmap.UnlockBits(data);}
            for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++){
                float ax=x+.5f-a.X,ay=y+.5f-a.Y,u=(ax*cy-ay*cx)/det,v=(ay*bx-ax*by)/det;
                if(u<0 || u>=1 || v<0 || v>=1)continue;
                float z=a.Z+(b.Z-a.Z)*u+(c.Z-a.Z)*v;int id=y*width+x;
                if(z>depth[id]){depth[id]=z;selection[id]=ObjectId;colors[id]=pixels[(int)(v*th)*tw+(int)(u*tw)];}
            }
        }
        internal bool BackWallVisible{get{return cos>-.12;}}
        internal bool LeftWallVisible{get{return sin>-.15;}}
        public void Dispose(){image.Dispose();}
    }
}
