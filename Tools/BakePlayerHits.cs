using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Threading;

// Run from the Unity project root with .NET Framework and System.Drawing.
class BakePlayerHits {
    const string Prism="Assets/PrismFollow/Resources/PrismFollow/";
    const string Combat="Assets/PrismCombat/Resources/PrismCombat/";
    const string Gallery="Assets/NightGallery/Resources/Gallery/";
    static double Ramp(double x,double a,double b){
        double t=Math.Max(0,Math.Min(1,(x-a)/(b-a)));
        return t*t*(3-2*t);
    }
    static double Curve(double[] keys,double t){
        for(int i=2;i<keys.Length;i+=2)
            if(t<=keys[i])return keys[i-1]+(keys[i+1]-keys[i-1])*Ramp(t,keys[i-2],keys[i]);
        return keys[keys.Length-1];
    }
    static void Meta(string path,string template,double x,double y){
        if(File.Exists(path+".meta"))return;
        string s=File.ReadAllText(template+".meta");
        s=Regex.Replace(s,@"guid: [0-9a-f]{32}","guid: "+Guid.NewGuid().ToString("N"));
        s=Regex.Replace(s,@"spritePivot: [^\r\n]+","spritePivot: {x: "+x+", y: "+y+"}");
        File.WriteAllText(path+".meta",s);
    }
    static void Pose(string form,string kind,int count){
        bool air=kind=="Air",heavy=kind=="Heavy";
        string source=form=="Prism"?Prism+(air?"Jump/035":"Idle/001"):Combat+form+(air?"AirPose/020":"Idle/001");
        source+=".png";
        string dir=Prism+"Hit/"+form+"/"+kind+"/";
        Directory.CreateDirectory(dir);
        double[] recoil=heavy?new double[]{0,.25,.18,1,.32,.94,.63,.18,.76,-.16,1,0}:
            air?new double[]{0,.25,.28,1,.55,.85,1,0}:new double[]{0,.36,.26,1,.65,.24,.82,-.08,1,0};
        using(var src=new Bitmap(source)){
            var pivot=Regex.Match(File.ReadAllText(source+".meta"),@"spritePivot: \{x: ([\d.]+), y: ([\d.]+)");
            int px=(int)Math.Round(src.Width*double.Parse(pivot.Groups[1].Value));
            int py=src.Height-(int)Math.Round(src.Height*double.Parse(pivot.Groups[2].Value));
            int w=src.Width+160,h=src.Height+128;
            int[,] tex=new int[src.Width,src.Height];
            for(int y=0;y<src.Height;y++)for(int x=0;x<src.Width;x++)tex[x,y]=src.GetPixel(x,y).ToArgb();
            for(int f=0;f<count;f++)using(var dst=new Bitmap(w,h)){
                double t=(double)f/(count-1),r=Curve(recoil,t);
                double lag=Curve(recoil,Math.Max(0,t-.12))*(1-Ramp(t,.8,1));
                double bend=(heavy?28:air?23:13)*r;
                double squat=heavy?Curve(new double[]{0,6,.24,12,.56,30,.73,16,1,0},t):air?0:7*r;
                // Inverse pose sampling in foot space. The hips absorb the blow first,
                // then the head and the free ends of the cloth and weapon catch up.
                for(int j=0;j<h;j++){
                    double y=py+64-j;
                    double hip=air?1:Ramp(y,0,112-squat);
                    double v=y+hip*squat;
                    double knee=Math.Sin(Math.PI*Ramp(v,0,112));
                    double neck=Ramp(v,142,191);
                    for(int i=0;i<w;i++){
                        double x=i-80-px;
                        double distal=Ramp(Math.Abs(x),30,130);
                        double flex=air?1:Ramp(v,0,90);
                        double tilt=bend*.0174533*Ramp(v,60,133);
                        double baseX=(heavy?17:8)*r*hip+(air?0:-12*knee*r);
                        double u=x-baseX-(lag-r)*neck*18;
                        double height=v-112+flex*distal*(lag-r)*27;
                        double a=tilt*(1-.55*distal)+neck*lag*.12;
                        double ca=Math.Cos(a),sa=Math.Sin(a);
                        // The haft and head pivot as a single rigid piece at the wrist.
                        if(form=="Hammer" && x>54){
                            double weight=Ramp(x,54,100);
                            double angle=air?bend*.0035+lag*.035:-(squat+lag*6)/173;
                            double dx=x-48-r*17,dy=y-117+squat+lag*6;
                            double wx=48+dx*Math.Cos(angle)-dy*Math.Sin(angle);
                            double wy=117+dx*Math.Sin(angle)+dy*Math.Cos(angle);
                            u=(u*ca-height*sa)*(1-weight)+wx*weight;
                            height=(height*ca+(x-baseX-(lag-r)*neck*18)*sa)*(1-weight)+(wy-112)*weight;
                            ca=1;sa=0;
                        }
                        int sx=px+(int)Math.Round(u*ca-height*sa);
                        int sy=py-(int)Math.Round(112+height*ca+u*sa);
                        if(sx>=0&&sy>=0&&sx<src.Width&&sy<src.Height&&tex[sx,sy]>>24!=0)
                            dst.SetPixel(i,j,Color.FromArgb(tex[sx,sy]));
                    }
                }
                string path=dir+f.ToString("000")+".png";
                dst.Save(path,ImageFormat.Png);
                Meta(path,source,(px+80.0)/w,(h-py-64.0)/h);
            }
        }
    }
    static void Sparks(){
        string dir=Gallery+"PlayerImpact/";
        Directory.CreateDirectory(dir);
        for(int f=0;f<18;f++)using(var b=new Bitmap(320,320))using(var g=Graphics.FromImage(b)){
            Random random=new Random(31);
            g.TranslateTransform(160,160);
            for(int i=0;i<23;i++){
                double angle=random.NextDouble()*Math.PI*2;
                double t=(double)f/(9+random.Next(10));
                double speed=35+random.Next(105);
                if(t>=1)continue;
                double d=3+speed*(1-(1-t)*(1-t));
                double len=(1-t)*(i%4==0?49:21),width=(1-t)*(i%3==0?5:2);
                double c=Math.Cos(angle),s=Math.Sin(angle);
                float x=(float)(c*d),y=(float)(s*d+28*t*t);
                int alpha=(int)(255*(1-t*t));
                using(var pen=new SolidBrush(Color.FromArgb(alpha,i%3==0?Color.White:i%3==1?Color.FromArgb(255,197,102):Color.FromArgb(255,73,111)))){
                    g.FillPolygon(pen,new PointF[]{new PointF(x,y),new PointF((float)(x-c*len*.4-s*width),(float)(y-s*len*.4+c*width)),new PointF((float)(x-c*len),(float)(y-s*len)),new PointF((float)(x-c*len*.4+s*width),(float)(y-s*len*.4-c*width))});
                }
            }
            string p=dir+f.ToString("000")+".png";
            b.Save(p,ImageFormat.Png);Meta(p,Prism+"Idle/001.png",.5,.5);
        }
    }
    static void Sound(string name,double hz,double tail,int seed){
        string p=Gallery+"Sound/"+name+".wav";
        const int rate=44100;
        int samples=(int)(rate*tail);
        var rng=new Random(seed);
        double previous=0,low=0;
        using(var writer=new BinaryWriter(File.Create(p))){
            writer.Write("RIFF".ToCharArray());writer.Write(36+2*samples);
            writer.Write("WAVEfmt ".ToCharArray());writer.Write(16);writer.Write((short)1);writer.Write((short)1);
            writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
            writer.Write("data".ToCharArray());writer.Write(2*samples);
            for(int i=0;i<samples;i++){
                double t=i/(double)rate,n=rng.NextDouble()*2-1;
                low+=.18*(n-low);
                double body=Math.Sin(Math.PI*2*hz*(t+.043*(1-Math.Exp(-t*63))))*Math.Exp(-t*6/tail);
                double crack=(n-previous)*Math.Exp(-t*165);
                double sound=.62*body+.29*crack+.66*low*Math.Exp(-t*5/tail);
                previous=n;
                writer.Write((short)(29000*Math.Tanh(sound)*Ramp(t,0,.0008)*(1-Ramp(t,tail*.75,tail))));
            }
        }
        Meta(p,Gallery+"Sound/Boot1.wav",0,0);
    }
    static void Main(){
        Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        foreach(string form in new[]{"Prism","Bow","Hammer"}){
            Pose(form,"Light",8);Pose(form,"Heavy",18);Pose(form,"Air",11);
        }
        Sparks();
        Sound("PlayerLight",145,.18,42);Sound("PlayerHeavy",78,.34,87);Sound("PlayerAir",194,.23,96);
    }
}
