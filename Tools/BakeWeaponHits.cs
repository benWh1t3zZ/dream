using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;

class BakeWeaponHits {
    const string Root="Assets/NightGallery/Resources/Gallery/";
    static string[] names={"PrismCut","PrismCross","PrismBreak","BowPierce","BowThrough","HammerSweep","HammerReverse","HammerCrush"};
    static int[] counts={9,11,15,7,12,12,14,18};
    static void Meta(string path,string sample){
        if(!File.Exists(path+".meta"))
            File.WriteAllText(path+".meta",Regex.Replace(File.ReadAllText(Root+sample+".meta"),@"guid: [a-f0-9]{32}","guid: "+Guid.NewGuid().ToString("N")));
    }
    static PointF Point(double x,double y){return new PointF((float)x,(float)y);}
    static void Shard(Graphics g,double x,double y,double a,double length,double w,Color color,double opacity){
        double c=Math.Cos(a),s=Math.Sin(a);
        using(var brush=new SolidBrush(Color.FromArgb((int)(255*Math.Min(1,Math.Max(0,opacity))),color)))
            g.FillPolygon(brush,new[]{Point(x+c*length,y+s*length),Point(x-s*w,y+c*w),Point(x-c*length*.62,y-s*length*.62),Point(x+s*w,y-c*w)});
    }
    static void Draw(int k,int frame,Graphics g){
        g.TranslateTransform(128,128);
        double t=(double)frame/counts[k],fade=1-t*t,expand=1-Math.Pow(1-t,3);
        Color hue=new[]{Color.Cyan,Color.MediumPurple,Color.DeepSkyBlue,Color.Gold,Color.Khaki,Color.Orange,Color.Coral,Color.DarkOrange}[k];
        bool bow=k==3||k==4,hammer=k>=5;
        double axis=new[]{-.69,.72,-.06,0,0,.18,-.94,1.57}[k];
        Random rand=new Random(159+k);
        int n=hammer?18:bow?7:k==0?3:9;
        for(int i=0;i<n;i++){
            double a=bow?(rand.NextDouble()-.5)*1.45:rand.NextDouble()*Math.PI*2;
            double d=expand*(30+rand.Next(68)),x=d*Math.Cos(a),y=d*Math.Sin(a)+(hammer?22:8)*t*t;
            double w=(hammer?4:bow?1.7:3.7)*fade;
            double l=(5+rand.Next(14))*fade;
            Shard(g,x,y,a,l,w,hue,fade);
            Shard(g,x,y,a,l*.78,w*.43,Color.White,fade);
        }
        if(hammer || k==4){
            double r=9+expand*(k==7?98:74);
            for(int j=0;j<38;j++){
                double a=j*Math.PI/19;
                if(k==5&&Math.Cos(a)<-.1 || k==6&&Math.Sin(a)>.2 || j%9==0)continue;
                double squash=k==7?.52:1;
                Shard(g,r*Math.Cos(a),r*Math.Sin(a)*squash,a+1.57,r*.13,4*fade,hue,fade*.88);
            }
        }
        double flash=Math.Max(0,1-t*1.55);
        double reach=(frame==0?31:bow?114:94)*Math.Sqrt(flash);
        if(k==1||k==2||k==7)Shard(g,0,0,axis+1.57,reach*.85,6*flash,hue,flash);
        if(k==4)foreach(int sign in new[]{-1,1})Shard(g,12,sign*13,0,reach*.72,2*flash,hue,flash);
        Shard(g,0,0,axis,reach,10*flash,hue,flash);
        Shard(g,0,0,axis,reach*.94,4*flash,Color.White,flash*2);
        Shard(g,0,0,axis+1.57,reach*.37,3*flash,Color.White,flash*2);
        Shard(g,0,0,0,14*flash,13*flash,Color.White,flash*2);
    }
    static void Impact(string key,int kind){
        string file=Root+"Sound/"+key+".wav";
        int rate=44100,n=new[]{9702,6174,13230}[kind];
        var rng=new Random(937+kind);
        using(var w=new BinaryWriter(File.Create(file))){
            w.Write("RIFF".ToCharArray());w.Write(36+n*2);w.Write("WAVEfmt ".ToCharArray());
            w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate*2);
            w.Write((short)2);w.Write((short)16);w.Write("data".ToCharArray());w.Write(n*2);
            double prev=0,low=0;
            for(int i=0;i<n;i++){
                double t=i/(double)rate,u=i/(double)n,z=2*rng.NextDouble()-1;
                low+=.13*(z-low);
                double v=.28*(z-prev)*Math.Exp(-190*t);
                prev=z;
                if(kind==0)v+=(.33*Math.Sin(13277*t)+.17*Math.Sin(21507*t)+.11*Math.Sin(31154*t))*Math.Exp(-5*u);
                if(kind==1)v+=(z*.33+Math.Sin(4039*t+24*(1-Math.Exp(-110*t)))*.56)*Math.Exp(-7*u);
                if(kind==2)v+=(low+Math.Sin(454*t+13*(1-Math.Exp(-74*t)))*.78)*Math.Exp(-5*u);
                w.Write((short)(29000*Math.Tanh(v)*Math.Min(1,i/14.0)*Math.Min(1,(1-u)*12)));
            }
        }
        Meta(file,"Sound/Boot1.wav");
    }
    static void Main(){
        for(int k=0;k<names.Length;k++){
            string dir=Root+"WeaponHit/"+names[k]+"/";
            Directory.CreateDirectory(dir);
            for(int f=0;f<counts[k];f++)using(var b=new Bitmap(256,256)){
                using(var g=Graphics.FromImage(b))Draw(k,f,g);
                string p=dir+f.ToString("000")+".png";
                b.Save(p,ImageFormat.Png);Meta(p,"PlayerImpact/000.png");
            }
        }
        Impact("HitCrystal",0);Impact("HitBolt",1);Impact("HitHammer",2);
    }
}
