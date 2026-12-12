using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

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
        // Rounded furniture and toy shells use a bevelled superellipsoid.
        internal static StudioMesh Cushion(int steps,int rows)
        {
            Func<double,double> power=x=>Math.Sign(x)*Math.Pow(Math.Abs(x),.46);
            Func<double,double> normal=x=>Math.Sign(x)*Math.Pow(Math.Abs(x),1.54);
            var m=new StudioMesh();m.Rings(rows+1,steps,(j,i)=>{
                double a=i*Math.PI*2/steps,b=j*Math.PI/rows-Math.PI/2;
                double x=Math.Cos(a)*Math.Cos(b),y=Math.Sin(b),z=Math.Sin(a)*Math.Cos(b);
                return new Vertex(new StudioPoint(power(x)*.5,power(y)*.5,power(z)*.5),new StudioPoint(normal(x),normal(y),normal(z)));
            });return m;
        }
        internal static StudioMesh Solid(bool round,double taper,int segments=16)
        {
            var m=new StudioMesh();int corners=round?segments:4,steps=corners*2;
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
        private static readonly StudioMesh CushionMesh=StudioMesh.Cushion(20,12),SmallCushion=StudioMesh.Cushion(12,8);
        private static readonly StudioMesh Cone=StudioMesh.Solid(true,.05,24),Shade=StudioMesh.Solid(true,.52,24);
        private static readonly StudioMesh Ball=StudioMesh.Globe(36,24),Detail=StudioMesh.Globe(14,9),Tiny=StudioMesh.Globe(8,5);
        private static readonly StudioMesh SmallTube=StudioMesh.Solid(true,1,7),SmallSleeve=StudioMesh.Solid(true,.76,7);
        private ScreenVertex[] vertices=new ScreenVertex[200];
        private readonly int width,height;
        private readonly int[] colors;
        private int[] selection,frontSelection,baseColors,baseSelection;
        private readonly float[] depth;
        private float[] baseDepth;
        internal CancellationToken RenderToken;
        private Bitmap image,frontImage;
        private double sin,cos,tilt,rise,scale,offsetX,offsetY;
        internal int ObjectId;
        internal int Lighting=1;
        internal int TextureMode;
        internal bool Fast,Preview;
        internal bool InFront{get{return cos>.95 && tilt<.56;}}
        internal void Cushion(StudioFrame f,double x,double y,double z,double w,double h,double d,int color)
        {Shape(!Fast && w*scale>48?CushionMesh:SmallCushion,f,x,y,z,w,h,d,color);}
        internal void Taper(StudioFrame f,double x,double y,double z,double w,double h,double d,int color,bool tip)
        {Shape(tip?Cone:Shade,f,x,y,z,w,h,d,color);}
        internal void Face(StudioPoint a,StudioPoint b,StudioPoint c,StudioPoint d,int color,double shade=1)
        {
            var v=Project(a);var t=Project(b);var u=Project(c);var z=Project(d);
            v.Light=t.Light=u.Light=z.Light=(float)shade;
            Triangle(v,t,u,color);Triangle(u,z,v,color);
        }
        internal const int Scenery=-9;
        internal StudioRenderer(int w,int h,StudioFloor floor,double yaw,double pitch,double zoom,bool focus=false)
        {
            width=w;height=h;SetView(floor,yaw,pitch,zoom,focus);
            colors=new int[w*h];selection=new int[w*h];depth=new float[w*h];
        }
        internal void SetView(StudioFloor floor,double yaw,double pitch,double zoom,bool focus)
        {
            int w=width,h=height;sin=Math.Sin(yaw);cos=Math.Cos(yaw);tilt=Math.Sin(pitch);rise=Math.Cos(pitch);
            double xmin=999,xmax=-999,ymin=999,ymax=-999;
            double left=focus?floor.Seats[0].Origin.X-1.03:floor.Left,right=focus?floor.Cabinet.Origin.X+.78:floor.Right;
            double back=focus?-2.76:StudioFloor.Back,front=focus?2.56:StudioFloor.Front;
            foreach(double x in new[]{left,right})foreach(double z in new[]{back,front})
                foreach(double y in new[]{focus?0:-.22,focus?1.76:z==StudioFloor.Back?2.72:1.40}){
                    double sx=x*cos-z*sin,sy=(x*sin+z*cos)*tilt-y*rise;
                    xmin=Math.Min(xmin,sx);xmax=Math.Max(xmax,sx);ymin=Math.Min(ymin,sy);ymax=Math.Max(ymax,sy);
                }
            // The normal view fills the window and keeps the open arc at eye level.
            // Oblique cameras still fit the whole plan for inspecting routes.
            if(InFront && !focus){
                double span=floor.Right-floor.Left;
                double fit=Math.Min(w/(span-.23),h/5.83)*zoom;
                offsetX=w*.5-(floor.Right+floor.Left)*.5*fit;
                offsetY=h*.54+1.13*fit;
                scale=fit;
                return;
            }
            double pad=Math.Min(h*.09,40);
            scale=Math.Min((w-12)/Math.Max(1,xmax-xmin),(h-pad-12)/Math.Max(1,ymax-ymin))*zoom;
            offsetX=w*.5-(xmax+xmin)*.5*scale;offsetY=(h+pad)*.5-(ymax+ymin)*.5*scale;
        }
        internal void CenterOn(StudioPoint center,double zoom)
        {
            scale=Math.Min(width/3.68,height/2.56)*zoom;offsetX=offsetY=0;
            var p=Project(center);offsetX=width*.50-p.X;offsetY=height*.52-p.Y;
        }
        internal void PortraitView()
        {
            scale=Math.Min(width*.54,height*.367);offsetX=width*.50;offsetY=height*.94;
        }
        internal static Color ColorOf(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
        private ScreenVertex Project(StudioPoint p)
        {
            double d=p.X*sin+p.Z*cos;
            return new ScreenVertex{X=(float)(offsetX+(p.X*cos-p.Z*sin)*scale),Y=(float)(offsetY+(d*tilt-p.Y*rise)*scale),Z=(float)(d*rise+p.Y*tilt)};
        }
        internal PointF Point(StudioPoint p){var s=Project(p);return new PointF(s.X,s.Y);}
        // Saved on the UI thread when a depth layer is committed. The next camera can
        // move on a worker without moving labels on the last visible frame.
        internal Func<StudioPoint,PointF> CaptureProjection()
        {
            double x=offsetX,y=offsetY,k=scale,s=sin,c=cos,t=tilt,v=rise;
            return p=>new PointF((float)(x+(p.X*c-p.Z*s)*k),(float)(y+((p.X*s+p.Z*c)*t-p.Y*v)*k));
        }
        internal int Pick(int x,int y){return x>=0 && y>=0 && x<width && y<height?(frontSelection??selection)[y*width+x]:Scenery;}
        internal void Clear(bool dark)
        {
            ClearGradient(dark?0x19262b:0xe6eeee,dark?0x273438:0xf8efdf);
        }
        internal void ClearGradient(int a,int b)
        {
            ObjectId=Scenery;TextureMode=0;
            if(selection==null)selection=new int[colors.Length];
            for(int y=0,id=0;y<height;y++){
                if((y&63)==0)RenderToken.ThrowIfCancellationRequested();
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
        internal void SaveRoom()
        {
            if(baseColors==null){
                baseColors=new int[colors.Length];baseDepth=new float[colors.Length];baseSelection=new int[colors.Length];
            }
            Array.Copy(colors,baseColors,colors.Length);Array.Copy(depth,baseDepth,depth.Length);Array.Copy(selection,baseSelection,selection.Length);
        }
        internal void BeginFrame()
        {
            if(selection==null)selection=new int[colors.Length];
            Array.Copy(baseColors,colors,colors.Length);Array.Copy(baseDepth,depth,depth.Length);Array.Copy(baseSelection,selection,selection.Length);
        }
        // Only the worker touches the back buffers. The UI swaps the bitmap and
        // picking map together, after it accepts the matching camera projection.
        internal Bitmap Publish(out int[] map)
        {
            // Allocate a second set only if the worker renders another frame.
            // In particular, do not allocate a full-size bitmap in a UI callback.
            var back=frontImage;
            var ids=frontSelection;
            frontImage=image;image=back;frontSelection=selection;selection=ids;
            map=frontSelection;return frontImage;
        }
        internal Bitmap Image()
        {
            if(image==null)image=new Bitmap(width,height,PixelFormat.Format32bppRgb);
            var bits=image.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            try{Marshal.Copy(colors,0,bits.Scan0,colors.Length);}finally{image.UnlockBits(bits);}return image;
        }
        internal void Box(StudioFrame f,double x,double y,double z,double w,double h,double d,int color){Shape(Block,f,x,y,z,w,h,d,color);}
        internal void Oval(StudioFrame f,double x,double y,double z,double w,double h,double d,int color)
        {Shape(ScaleMesh(Math.Max(w,Math.Max(h,d))*scale),f,x,y,z,w,h,d,color);}
        private StudioMesh ScaleMesh(double size){if(Preview)return size>36?Detail:Tiny;return size>42 && !Fast?Ball:size>(Fast?15:8)?Detail:Tiny;}
        internal void Cylinder(StudioFrame f,double x,double y,double z,double w,double h,double d,int color){Shape(Preview?SmallTube:Tube,f,x,y,z,w,h,d,color);}
        private void Shape(StudioMesh m,StudioFrame f,double x,double y,double z,double w,double h,double d,int color)
        {
            RenderToken.ThrowIfCancellationRequested();
            Mesh(m,f.At(x,y,z),new StudioPoint(f.Cos,0,-f.Sin),new StudioPoint(0,1,0),new StudioPoint(f.Sin,0,f.Cos),w,h,d,color);
        }
        private static StudioPoint Cross(StudioPoint a,StudioPoint b){return new StudioPoint(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X);}
        internal void Link(StudioPoint a,StudioPoint b,double diameter,double thick,int color,bool tapered)
        {
            var delta=b.Minus(a);double length=delta.Length;if(length<.00001)return;
            var up=delta.Times(1/length);var side=Cross(up,Math.Abs(up.Z)<.88?new StudioPoint(0,0,1):new StudioPoint(0,1,0)).Unit();
            Mesh(!Preview && diameter*scale>12?(tapered?Sleeve:Tube):(tapered?SmallSleeve:SmallTube),StudioPoint.Between(a,b,.5),side,up,Cross(side,up),diameter,length,thick,color);
        }
        internal void Leaf(StudioPoint a,StudioPoint b,double width,double thickness,int color)
        {
            var v=b.Minus(a);var up=v.Unit();var side=Cross(up,new StudioPoint(0,1,0)).Unit();
            Mesh(ScaleMesh(width*scale*1.7),StudioPoint.Between(a,b,.5),side,up,Cross(side,up),width,v.Length,thickness,color);
        }
        internal void Shadow(StudioFrame f,double x,double z,double w,double d,double strength,double plane=.031)
        {
            var a=Project(f.At(x,plane,z));var b=Project(f.At(x+w/2,plane,z));var c=Project(f.At(x,plane,z+d/2));
            float bx=b.X-a.X,by=b.Y-a.Y,cx=c.X-a.X,cy=c.Y-a.Y,det=bx*cy-by*cx;
            if(Math.Abs(det)<.01)return;
            int dx=(int)Math.Ceiling(Math.Abs(bx)+Math.Abs(cx)),dy=(int)Math.Ceiling(Math.Abs(by)+Math.Abs(cy));
            int x0=Math.Max(0,(int)a.X-dx),x1=Math.Min(width-1,(int)a.X+dx),y0=Math.Max(0,(int)a.Y-dy),y1=Math.Min(height-1,(int)a.Y+dy);
            for(int j=y0;j<=y1;j++)for(int i=x0;i<=x1;i++){
                float px=i+.5f-a.X,py=j+.5f-a.Y,u=(px*cy-py*cx)/det,v=(py*bx-px*by)/det;
                double falloff=1-u*u-v*v;if(falloff<=0)continue;
                int id=j*width+i;float test=a.Z+(b.Z-a.Z)*u+(c.Z-a.Z)*v;
                if(test>=depth[id])colors[id]=Blend(colors[id],0x120f1c,falloff*falloff*strength);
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
                    Z=(float)(o.Z+p.X*xz+p.Y*yz+p.Z*zz),Light=(float)(.748+.37*(n.X*lx+n.Y*ly+n.Z*lz)+.185*Math.Max(0,n.X*fx+n.Y*fy+n.Z*fz))};
            }
            for(int i=0;i<m.Faces.Count;i+=3){
                var a=vertices[m.Faces[i]];var b=vertices[m.Faces[i+1]];var c=vertices[m.Faces[i+2]];
                if((b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X)<=.025f)continue;
                Triangle(a,b,c,color);
            }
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
            if(Lighting==2){green=green*87/100;blue=blue*76/100;}
            if(Lighting==3){
                if(red>245 && green>223 && blue>147 && blue<190){red=255;green=208;blue=126;}
                else{red=red*71/100;green=green*75/100;blue=blue*91/100;}
            }
            for(int y=top;y<=bottom;y++){
                float u=(left+.5f-a.X)*ux+(y+.5f-a.Y)*uy,v=(left+.5f-a.X)*vx+(y+.5f-a.Y)*vy;
                for(int x=left,id=y*width+left;x<=right;x++,id++,u+=ux,v+=vx){
                    if(u<-.0001f || v<-.0001f || u+v>1.0001f)continue;
                    float z=a.Z+u*dz1+v*dz2;if(z<=depth[id])continue;
                    float l=a.Light+u*dl1+v*dl2;
                    if(TextureMode!=0 && !Preview){
                        int hash=unchecked((x*17317+y*3343)^(id*19421));hash^=hash>>9;
                        if(TextureMode==1)l+=((hash&63)-31)*.0021f;
                        else if(TextureMode==2)l+=((hash&15)-8)*.002f+(((y*23+(x>>4))&31)-15)*.0017f;
                        else l+=((hash&15)-8)*.002f+(((x*43+(y>>3))&31)-15)*.0025f;
                    }
                    colors[id]=(Math.Min(255,(int)(red*l))<<16)|(Math.Min(255,(int)(green*l))<<8)|Math.Min(255,(int)(blue*l));
                    depth[id]=z;selection[id]=ObjectId;
                }
            }
        }
        internal void Mat(double x,double z,double w,double d,double y,double radius,int color)
        {
            var middle=Project(new StudioPoint(x,y,z));middle.Light=1;
            radius=Math.Min(radius,Math.Min(w,d)*.5);ScreenVertex first=new ScreenVertex(),last=first;
            for(int corner=0;corner<4;corner++){
                double cx=x+(corner==0 || corner==3?1:-1)*(w*.5-radius);
                double cz=z+(corner<2?1:-1)*(d*.5-radius);
                for(int step=0;step<=8;step++){
                    double a=(corner+step/8.0)*Math.PI*.5;
                    var v=Project(new StudioPoint(cx+Math.Cos(a)*radius,y,cz+Math.Sin(a)*radius));v.Light=1;
                    if(corner==0 && step==0)first=v;else Triangle(middle,last,v,color);last=v;
                }
            }
            Triangle(middle,last,first,color);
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
            Panel(upperLeft,upperRight,lowerLeft,new StudioTexture(bitmap));
        }
        internal void Panel(StudioPoint upperLeft,StudioPoint upperRight,StudioPoint lowerLeft,StudioTexture texture)
        {
            var a=Project(upperLeft);var b=Project(upperRight);var c=Project(lowerLeft);
            float bx=b.X-a.X,by=b.Y-a.Y,cx=c.X-a.X,cy=c.Y-a.Y,det=bx*cy-by*cx;
            if(det<.05)return;
            int left=Math.Max(0,(int)Math.Floor(Math.Min(a.X,Math.Min(b.X,Math.Min(c.X,b.X+cx))))),right=Math.Min(width-1,(int)Math.Ceiling(Math.Max(a.X,Math.Max(b.X,Math.Max(c.X,b.X+cx)))));
            int top=Math.Max(0,(int)Math.Floor(Math.Min(a.Y,Math.Min(b.Y,Math.Min(c.Y,b.Y+cy))))),bottom=Math.Min(height-1,(int)Math.Ceiling(Math.Max(a.Y,Math.Max(b.Y,Math.Max(c.Y,b.Y+cy)))));
            var pixels=texture.Pixels;int tw=texture.Width,th=texture.Height;
            for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++){
                float ax=x+.5f-a.X,ay=y+.5f-a.Y,u=(ax*cy-ay*cx)/det,v=(ay*bx-ax*by)/det;
                if(u<0 || u>=1 || v<0 || v>=1)continue;
                float z=a.Z+(b.Z-a.Z)*u+(c.Z-a.Z)*v;int id=y*width+x;
                if(z>depth[id]){depth[id]=z;selection[id]=ObjectId;colors[id]=pixels[(int)(v*th)*tw+(int)(u*tw)];}
            }
        }
        internal bool BackWallVisible{get{return cos>-.12;}}
        internal bool SideWallVisible{get{return sin<-.32 && tilt<.84;}}
        // Project light through the mullions in world coordinates. The streaks stay on
        // the floor when the camera moves and do not tint a passing character.
        internal void FloorLight(double edge)
        {
            if(tilt<.001 || Fast)return;
            double dx=(cos-sin*.58)/scale;
            for(int y=0;y<height;y++){
                if((y&31)==0)RenderToken.ThrowIfCancellationRequested();
                double z=(y-offsetY)/(tilt*scale);
                double line=(sin+cos*.58)*z-dx*offsetX-edge;
                for(int x=0,id=y*width;x<width;x++,id++,line+=dx){
                    if(depth[id]==float.MinValue)continue;
                    double t=line/2.20;
                    double slit=Math.Min(1,Math.Abs(t-Math.Floor(t+.5))*17);
                    double falloff=Math.Max(0,Math.Min(1,(5.1-line)*.21));
                    double k=slit*falloff;
                    if(Lighting==3){
                        colors[id]=Blend(colors[id],0x142640,.36-.14*k);
                    }else{
                        if(k<.6)colors[id]=Blend(colors[id],0x4e3542,(.6-k)*.38);
                        else colors[id]=Blend(colors[id],Lighting==1?0xffedc3:0xffbf6c,(k-.6)*.46);
                    }
                }
            }
        }
        internal void Finish()
        {
            // A soft skylight across the floor and contact shading at the junctions of solids.
            // Run once for a fixed room, never for an animation tick.
            int step=Math.Max(1,(int)(scale*.032));
            for(int y=step;y<height-step;y++)for(int x=step,id=y*width+step;x<width-step;x++,id++){
                if(x==step && (y&31)==0)RenderToken.ThrowIfCancellationRequested();
                float z=depth[id];if(z==float.MinValue)continue;
                float amount=0;
                if(depth[id-step]-z>.11 && depth[id-step]-z<.7)amount+=.067f;
                if(depth[id+step]-z>.11 && depth[id+step]-z<.7)amount+=.067f;
                if(depth[id-width*step]-z>.11 && depth[id-width*step]-z<.7)amount+=.105f;
                if(!Fast){
                    // Softer, diagonal contact penumbra under chair feet, trim and props.
                    float left=depth[id-width*step-step]-z,right=depth[id-width*step+step]-z;
                    if(left>.09 && left<.62)amount+=.047f;
                    if(right>.09 && right<.62)amount+=.035f;
                }
                if(amount>0)colors[id]=Blend(colors[id],0x341e22,amount);
                int color=colors[id];
                // Warm, narrow bounce below under-desk light strips.
                if(y>height/2 && (color>>16&255)>249 && (color>>8&255)>231 && (color&255)>108 && (color&255)<183){
                    for(int n=1;n<step*4 && y+n<height;n++){
                        int below=id+n*width;
                        if(Math.Abs(depth[below]-z)>.38)break;
                        colors[below]=Blend(colors[below],0xffbd62,.14*(1-n/(4.0*step)));
                    }
                }
            }
        }
        public void Dispose(){if(image!=null)image.Dispose();if(frontImage!=null)frontImage.Dispose();}
    }
}
