using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Snowrail.Map.Presentation
{
    // Digest covers both the world signature and the packed exploration bits.
    public static class PcgExplorationFile
    {
        public static void Save(string path,string world,byte[] cells)
        {
            byte[] payload;
            using(var m=new MemoryStream())
            using(var w=new BinaryWriter(m,Encoding.UTF8,true))
            {
                w.Write(0x31584653);w.Write(world);w.Write(cells.Length);
                byte[] bits=new byte[(cells.Length+7)/8];
                for(int i=0;i<cells.Length;i++)if(cells[i]!=0)bits[i>>3]|=(byte)(1<<(i&7));
                w.Write(bits);w.Flush();payload=m.ToArray();
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var s=File.Create(tmp))using(var hash=SHA256.Create()){
                    s.Write(payload,0,payload.Length);s.Write(hash.ComputeHash(payload),0,32);s.Flush(true);}
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        public static byte[] Read(string path,string world,int count)
        {
            if(!File.Exists(path))return null;
            int packed=(count+7)/8;
            if(new FileInfo(path).Length>packed+4096)throw new InvalidDataException("探索存档尺寸异常。");
            byte[] data=File.ReadAllBytes(path);
            if(data.Length<packed+40)throw new InvalidDataException("探索存档残缺。");
            int n=data.Length-32;
            using(var hash=SHA256.Create()){
                var actual=hash.ComputeHash(data,0,n);
                for(int i=0;i<32;i++)if(actual[i]!=data[n+i])throw new InvalidDataException("探索存档校验失败。");}
            using(var m=new MemoryStream(data,0,n,false))
            using(var r=new BinaryReader(m)){
                if(r.ReadInt32()!=0x31584653||r.ReadString()!=world||r.ReadInt32()!=count||n-m.Position!=packed)
                    throw new InvalidDataException("探索存档不属于当前世界版本。");
                var bits=r.ReadBytes(packed);var result=new byte[count];
                for(int i=0;i<count;i++)if((bits[i>>3]&(1<<(i&7)))!=0)result[i]=255;
                return result;}
        }
    }
}
