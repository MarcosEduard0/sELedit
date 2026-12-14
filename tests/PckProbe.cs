using System;
using System.IO;
using System.Linq;
using System.Text;
using sELedit;
class PckProbe
{
 static void Check(bool ok,string message) { if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message); }
 static void Synthetic(int entrySize)
 {
  bool wide=entrySize!=276; uint version=wide?0x20003u:0x20002u; int footerSize=wide?288:280;
  byte[] payload=Encoding.ASCII.GetBytes("hello pck"); byte[] entry=new byte[entrySize];
  using(var w=new BinaryWriter(new MemoryStream(entry))) {w.Write(Encoding.ASCII.GetBytes("sample.txt"));w.BaseStream.Position=wide?264:260;if(wide)w.Write(0UL);else w.Write(0u);w.Write(payload.Length);w.Write(payload.Length);}
  byte[] packed=PCKZlib.Compress(entry,9);byte[] footer=new byte[footerSize];
  using(var w=new BinaryWriter(new MemoryStream(footer))) {w.BaseStream.Position=4;w.Write(version);if(wide)w.Write((ulong)payload.Length ^ unchecked((ulong)(long)(int)0xa8937462));else w.Write((uint)payload.Length ^0xa8937462u);w.BaseStream.Position=footerSize-8;w.Write(1);w.Write(version);}
  string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sample-"+entrySize+".pck");
  using(var w=new BinaryWriter(File.Create(path))) {w.Write(payload);w.Write(packed.Length^unchecked((int)0xa8937462));w.Write(packed.Length^unchecked((int)0xf1a43653));w.Write(packed);w.Write(footer);}
  using(var p=new PCKs(path)) {Check(p.Files.Count==1&&p.ReadFile(p.PckFile,p.Files[0]).SequenceEqual(payload),"PCK entry "+entrySize);p.PckFile.Seek(0,SeekOrigin.End);Check(p.PckFile.ReadBytes(0).Length==0,"EOF position "+entrySize);bool bad=false;try {p.PckFile.Seek(1,SeekOrigin.End);}catch(InvalidDataException){bad=true;}Check(bad,"out-of-range seek rejected "+entrySize);}
 }
 static int Main(string[] args)
 {
  try {
   foreach(int size in new[]{276,284,288}) Synthetic(size);
   foreach(string path in args) using(var p=new PCKs(path)) {Console.WriteLine(path+" COUNT="+p.Files.Count);foreach(var e in p.Files.Where(e=>e.Path.EndsWith("iconlist_ivtrm.txt")||e.Path.EndsWith("item_color.txt"))) {byte[] raw=p.ReadFile(p.PckFile,e);Check(raw.Length==e.Size,e.Path+" complete content");}}
   return 0;
  } catch(Exception ex) {Console.Error.WriteLine(ex);return 1;}
 }
}
