using SkiaSharp;
using System.Text;
using System.Globalization;

var output=Path.GetFullPath(args[0]);Directory.CreateDirectory(output);
var concepts=new[]{
 new Concept("A","Branchlight","A clear history trail", "#0B1731","#183C60",[
  new("M42 36V92M42 64C42 49 87 66 87 37",null,"#43E4F1",11),
  new(Circle(42,33,12),"#E7FDFF",null,0),new(Circle(42,94,12),"#48E5C2",null,0),new(Circle(87,34,12),"#43E4F1",null,0),
  new(Circle(42,33,5),"#132B48",null,0),new(Circle(42,94,5),"#132B48",null,0),new(Circle(87,34,5),"#132B48",null,0)]),
 new Concept("B","Change Lens","Find the change", "#211840","#453273",[
  new("M38 30V24Q38 19 43 19H76L95 38V77",null,"#CDBDFF",6),new("M76 20V38H94",null,"#CDBDFF",6),
  new(Circle(57,65,24),null,"#A78BFA",9),new("M75 83L101 109",null,"#5DE9EF",12),
  new("M45 58H68M45 72H60",null,"#E9E1FF",5)]),
 new Concept("C","Layerflow","Files in motion", "#102D35","#185B60",[
  new("M24 47V98Q24 108 34 108H78",null,"#40D7BB",6),
  new("M35 34V89Q35 98 44 98H89",null,"#7AEFE7",5),
  new("M47 22H91Q99 22 99 30V80Q99 88 91 88H47Q39 88 39 80V30Q39 22 47 22Z","#153D48","#E4FFFF",5),
  new("M51 44H84M75 35L84 44L75 53",null,"#67F0E8",5),new("M85 67H52M61 58L52 67L61 76",null,"#81E7AB",5)])
};
if(args.Contains("--round2")) concepts=[
 new Concept("D","Timefold","A folded path through history", "#17162F","#343665",[
  new("M64 17L108 42V85L64 111L20 85V43Z","#242846",null,0),
  new("M64 17L108 42L86 55L64 42L42 55V80L64 93V111L20 85V43Z","#9C83FF",null,0),
  new("M108 42V85L64 111V86L86 73V55Z","#56E7DD",null,0),
  new("M20 43L42 55L64 42L86 55L108 42L64 17Z","#C3B5FF",null,0),
  new("M42 55L64 42L86 55L64 68Z","#5A69C2",null,0)]),
 new Concept("E","Event Horizon","The present meets its history", "#080D20","#17294A",[
  new("M15 74C2 54 107 32 116 53C129 77 23 98 15 74Z",null,"#E99687",5),
  new(Circle(65,64,29),"#080D20",null,0),
  new("M41 78C21 44 60 19 84 40",null,"#8C93FF",6),
  new("M84 40C105 60 90 88 68 92",null,"#59DDD9",6),
  new("M15 74C26 87 100 72 116 53",null,"#FFBA9F",6),
  new(Circle(103,38,4),"#FFF1DC",null,0)]),
 new Concept("F","Signal Kite","A bright way forward", "#102C42","#174756",[
  new("M63 17L109 58L75 93L25 53Z","#61EACF",null,0),
  new("M63 17L61 58L109 58Z","#CEFFF0",null,0),
  new("M25 53L61 58L75 93Z","#31B3B7",null,0),
  new("M61 58L109 58L75 93Z","#FFBE8E",null,0),
  new("M75 93C68 108 50 87 46 104C44 111 37 113 28 110",null,"#7BEAD7",4),
  new("M43 101L49 96L54 104L47 108Z","#F4BE9E",null,0)])
];
if(args.Contains("--tron")) concepts=[
 new Concept("G","Light Trail","Trace every change", "#02090F","#092A37",[
  new("M26 94V43Q26 29 40 29H98",null,"#43EDFF",8),
  new("M102 98H69Q57 98 57 85V64Q57 54 67 54H96",null,"#FF9C52",6),
  new("M27 94V46",null,"#C8FCFF",2),new(Circle(98,29,4),"#E4FFFF",null,0),new(Circle(96,54,3),"#FFF0C9",null,0)]),
 new Concept("H","Identity Disc","History at the speed of light", "#030911","#0B1D31",[
  new("M42 28A42 42 0 1 1 37 96",null,"#3CEBFF",5),
  new("M33 91A42 42 0 0 1 35 34",null,"#FF9A52",5),
  new(Circle(65,65,31),null,"#1689B6",2),new("M53 46L75 65L53 84",null,"#E0FDFF",5),
  new(Circle(104,49,3),"#F4FFFF",null,0)]),
 new Concept("I","Grid Portal","Enter the source", "#030C14","#072E3B",[
  new("M26 103L49 77M102 103L79 77M64 82V109M18 100H110M29 89H99",null,"#155E75",1.5f),
  new("M32 26H89L103 42V83L88 99H32L18 83V43Z",null,"#26E9FF",4),
  new("M45 40H77L89 51V75L77 87H45L33 75V51Z",null,"#178EC0",3),
  new("M56 49L77 64L56 79Z","#C9FCFF",null,0),new("M34 26H63",null,"#FFD2A1",3)])
];
if(args.Contains("--export-g"))
{
 var selected=concepts.Single(x=>x.Id=="G");
 using(var icon=RenderIcon(selected,512))using(var png=icon.Encode(SKEncodedImageFormat.Png,100))File.WriteAllBytes(Path.Combine(output,"AppIcon.png"),png.ToArray());
 using(var icon=RenderIcon(selected,1024))using(var png=icon.Encode(SKEncodedImageFormat.Png,100))File.WriteAllBytes(Path.Combine(output,"AppIcon-1024.png"),png.ToArray());
 File.WriteAllText(Path.Combine(output,"AppIcon.svg"),Svg(selected));
 int[] sizes=[16,24,32,48,64,128,256];var images=new List<byte[]>();
 foreach(var size in sizes){using var icon=RenderIcon(selected,size);using var png=icon.Encode(SKEncodedImageFormat.Png,100);images.Add(png.ToArray());}
 using var stream=File.Create(Path.Combine(output,"AppIcon.ico"));using var writer=new BinaryWriter(stream);
 writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);var offset=6+sizes.Length*16;
 for(int i=0;i<sizes.Length;i++){writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)0);writer.Write((byte)0);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(images[i].Length);writer.Write(offset);offset+=images[i].Length;}
 foreach(var bytes in images)writer.Write(bytes);
 Console.WriteLine("Exported Light Trail PNG, SVG and seven-size Windows icon.");return;
}
foreach(var concept in concepts){
 using var image=RenderIcon(concept,512);using var data=image.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(Path.Combine(output,concept.Id+"-"+concept.Name.Replace(" ","-").ToLowerInvariant()+".png"),data.ToArray());
 File.WriteAllText(Path.Combine(output,concept.Id+".svg"),Svg(concept));
 var frames=Path.Combine(output,"frames-"+concept.Id);Directory.CreateDirectory(frames);
 for(var i=0;i<48;i++){using var frame=Splash(concept,i/48f);using var png=frame.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(Path.Combine(frames,i.ToString("D3")+".png"),png.ToArray());}
}
using(var surface=SKSurface.Create(new SKImageInfo(1440,590))){
 var canvas=surface.Canvas;canvas.Clear(SKColor.Parse("#F3F6FC"));Text(canvas,"TFVC Explorer",55,56,31,"#14253D",true);Text(canvas,"Three code-drawn app icon directions",55,88,18,"#60718B");
 for(var i=0;i<concepts.Length;i++){
  var c=concepts[i];float x=42+i*466;
  using var card=Paint("#FFFFFF");canvas.DrawRoundRect(new SKRect(x,120,x+440,554),23,23,card);
  using(var icon=RenderIcon(c,180)){canvas.DrawImage(icon,x+130,153);}
  Text(canvas,c.Id+"  "+c.Name,x+28,382,27,"#14253D",true);Text(canvas,c.Subtitle,x+28,412,17,"#64738B");
  int[] sizes=[16,24,32,48];float sx=x+29;
  foreach(var size in sizes){using var icon=RenderIcon(c,size);canvas.DrawImage(icon,sx,470-size/2f);sx+=size+25;}
  Text(canvas,"16 / 24 / 32 / 48 px",x+28,522,14,"#71819A");
 }
 using var image=surface.Snapshot();using var png=image.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(Path.Combine(output,"icon-choices.png"),png.ToArray());
}
Console.WriteLine("Created three original vector concepts, icon previews and splash-animation frames.");

static string Circle(float x,float y,float r)=>FormattableString.Invariant($"M{x-r} {y}a{r} {r} 0 1 0 {r*2} 0a{r} {r} 0 1 0 {-r*2} 0Z");
static SKPaint Paint(string color,SKPaintStyle style=SKPaintStyle.Fill,float width=1)=>new(){Color=SKColor.Parse(color),IsAntialias=true,Style=style,StrokeWidth=width,StrokeCap=SKStrokeCap.Round,StrokeJoin=SKStrokeJoin.Round};
static void Text(SKCanvas canvas,string text,float x,float y,float size,string color,bool bold=false){using var face=SKTypeface.FromFamilyName("Segoe UI",bold?SKFontStyle.Bold:SKFontStyle.Normal);using var font=new SKFont(face,size);using var paint=Paint(color);canvas.DrawText(text,x,y,SKTextAlign.Left,font,paint);}
static void DrawIcon(SKCanvas canvas,Concept c,float x,float y,float size){
 canvas.Save();canvas.Translate(x,y);canvas.Scale(size/128f);
 using(var bg=Paint(c.Background)){bg.Shader=SKShader.CreateLinearGradient(new(10,0),new(115,128),[SKColor.Parse(c.Background),SKColor.Parse(c.End)],null,SKShaderTileMode.Clamp);canvas.DrawRoundRect(new SKRect(0,0,128,128),29,29,bg);}
 using(var sheen=Paint("#FFFFFF")){sheen.Color=sheen.Color.WithAlpha(10);canvas.DrawOval(new SKRect(-40,-60,120,75),sheen);}
 foreach(var layer in c.Layers){using var path=SKPath.ParseSvgPathData(layer.Path);if(layer.Fill is not null){using var p=Paint(layer.Fill);canvas.DrawPath(path,p);}if(layer.Stroke is not null){if(c.Id[0]>='G'){using var glow=Paint(layer.Stroke,SKPaintStyle.Stroke,layer.Width+2);glow.MaskFilter=SKMaskFilter.CreateBlur(SKBlurStyle.Normal,3.5f);glow.Color=glow.Color.WithAlpha(150);canvas.DrawPath(path,glow);}using var p=Paint(layer.Stroke,SKPaintStyle.Stroke,layer.Width);canvas.DrawPath(path,p);}}
 canvas.Restore();
}
static SKImage RenderIcon(Concept c,int size){using var surface=SKSurface.Create(new SKImageInfo(size,size));surface.Canvas.Clear(SKColors.Transparent);DrawIcon(surface.Canvas,c,0,0,size);return surface.Snapshot();}
static SKImage Splash(Concept c,float phase){
 using var surface=SKSurface.Create(new SKImageInfo(720,420));var canvas=surface.Canvas;
 using(var bg=Paint(c.Background)){bg.Shader=SKShader.CreateLinearGradient(new(0,0),new(720,420),[SKColor.Parse(c.Background),SKColor.Parse(c.End)],null,SKShaderTileMode.Clamp);canvas.DrawRect(new SKRect(0,0,720,420),bg);}
 using(var grid=Paint("#8CB9D5",SKPaintStyle.Stroke,1)){grid.Color=grid.Color.WithAlpha(16);for(int x=0;x<720;x+=40)canvas.DrawLine(x,0,x,420,grid);for(int y=0;y<420;y+=40)canvas.DrawLine(0,y,720,y,grid);}
 using(var orbit=Paint("#5BE9EE",SKPaintStyle.Stroke,1.5f)){orbit.Color=orbit.Color.WithAlpha(50);canvas.DrawOval(new SKRect(258,45,462,249),orbit);}
 float angle=phase*MathF.PI*2;float px=360+102*MathF.Cos(angle),py=147+102*MathF.Sin(angle);
 using(var glow=Paint("#53EBE7")){glow.MaskFilter=SKMaskFilter.CreateBlur(SKBlurStyle.Normal,9);canvas.DrawCircle(px,py,8,glow);}using(var dot=Paint("#A7FFEB"))canvas.DrawCircle(px,py,4,dot);
 DrawIcon(canvas,c,304,91,112);
 Text(canvas,"TFVC Explorer",224,290,38,"#F0F8FF",true);Text(canvas,"Your code. Every change. In view.",228,324,17,"#9CB7CB");
 using(var track=Paint("#4A6680")){track.Color=track.Color.WithAlpha(80);canvas.DrawRoundRect(new SKRect(236,362,484,366),2,2,track);}
 float sweep=(phase*340)%340;using(var bar=Paint("#67F0E8")){canvas.Save();canvas.ClipRoundRect(new SKRoundRect(new SKRect(236,362,484,366),2));canvas.DrawRoundRect(new SKRect(156+sweep,362,236+sweep,366),2,2,bar);canvas.Restore();}
 return surface.Snapshot();
}
static string Svg(Concept c){var b=new StringBuilder($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 128 128\"><defs><linearGradient id=\"bg\" x2=\"1\" y2=\"1\"><stop stop-color=\"{c.Background}\"/><stop offset=\"1\" stop-color=\"{c.End}\"/></linearGradient></defs><rect width=\"128\" height=\"128\" rx=\"29\" fill=\"url(#bg)\"/>");foreach(var l in c.Layers)b.Append(CultureInfo.InvariantCulture,$"<path d=\"{l.Path}\" fill=\"{l.Fill??"none"}\" stroke=\"{l.Stroke??"none"}\" stroke-width=\"{l.Width}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>");return b.Append("</svg>").ToString();}
record Layer(string Path,string? Fill,string? Stroke,float Width);
record Concept(string Id,string Name,string Subtitle,string Background,string End,Layer[] Layers);
