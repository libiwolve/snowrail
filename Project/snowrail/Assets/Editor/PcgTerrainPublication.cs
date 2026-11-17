using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Snowrail.ArtTools
{
    /// <summary>Durable rollback for the final terrain-file/asset/scene publication.
    /// No Unity objects are saved here. An unfinished publication must be recovered
    /// before loading its assets; committed publications are never rolled back.</summary>
    public sealed class PcgTerrainPublication
    {
        const string Root="Library/TerrainPublication";
        [Serializable] sealed class Entry { public string path,hash;public bool existed; }
        [Serializable] sealed class Record { public int schema=1;public Entry[] files; }
        readonly string folder;
        readonly Record record;
        public string BackupFolder=>folder;
        PcgTerrainPublication(string folder,Record record){this.folder=folder;this.record=record;}

        public static PcgTerrainPublication Begin(string operation,string[] files)
        {
            string active=Active(operation),previous=Current(operation);
            if(previous!=null&&!Terminal(previous))throw new IOException("存在未完成的地形发布，请先显式恢复："+operation);
            RequireSettled();
            var paths=files.SelectMany(p=>new[]{p,p+".meta"}).Select(Relative).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
            if(paths.Length==0)throw new ArgumentException("发布必须指定完整输出文件集合。");
            string id=Guid.NewGuid().ToString("N"),folder=Root+"/"+id;Directory.CreateDirectory(folder+"/before");
            var record=new Record{files=paths.Select(p=>new Entry{path=p,existed=File.Exists(p)}).ToArray()};
            for(int i=0;i<record.files.Length;i++)
            {
                var entry=record.files[i];if(!entry.existed)continue;
                string backup=folder+"/before/"+i;File.Copy(entry.path,backup);entry.hash=PcgGenerationFingerprint.HashFile(backup);
                if(entry.hash!=PcgGenerationFingerprint.HashFile(entry.path))throw new IOException("备份期间输出发生变化："+entry.path);
            }
            Write(folder+"/before.json",JsonUtility.ToJson(record,true));
            Write(folder+"/before.sha256",PcgGenerationFingerprint.HashFile(folder+"/before.json"));
            // The recovery pointer is published only after all backup bytes exist.
            Write(active,id);return new PcgTerrainPublication(folder,record);
        }

        public void Commit()
        {
            var saved=new Record{files=record.files.Select(e=>new Entry{path=e.path,existed=File.Exists(e.path),hash=File.Exists(e.path)?PcgGenerationFingerprint.HashFile(e.path):null}).ToArray()};
            Write(folder+"/committed.json",JsonUtility.ToJson(saved,true));
        }

        public static void RequireSettled()
        {
            if(!Directory.Exists(Root))return;
            foreach(string pointer in Directory.GetFiles(Root,"*.active"))
            {
                string pending=Current(Path.GetFileNameWithoutExtension(pointer));
                if(pending!=null&&!Terminal(pending))throw new IOException("地形发布尚未完成；请从原生成入口显式恢复后再打开或构建："+pointer);
            }
        }

        public static bool Recover(string operation)
        {
            string folder=Current(operation);if(folder==null||Terminal(folder))return false;
            string journal=folder+"/before.json";
            if(!File.Exists(journal)||!File.Exists(folder+"/before.sha256")||File.ReadAllText(folder+"/before.sha256")!=PcgGenerationFingerprint.HashFile(journal))
                throw new InvalidDataException("地形发布恢复记录损坏；不修改任何输出。");
            var record=JsonUtility.FromJson<Record>(File.ReadAllText(journal));
            if(record==null||record.schema!=1||record.files==null||record.files.Length==0||record.files.Any(e=>e==null))throw new InvalidDataException("地形发布恢复记录不完整。");
            if(record.files.Select(e=>Relative(e.path)).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=record.files.Length)throw new InvalidDataException("恢复路径重复。");
            // Verify every backup before touching any destination.
            for(int i=0;i<record.files.Length;i++)
            {
                var e=record.files[i];Relative(e.path);
                if(e.existed&&(!File.Exists(folder+"/before/"+i)||e.hash!=PcgGenerationFingerprint.HashFile(folder+"/before/"+i)))
                    throw new InvalidDataException("地形发布备份损坏："+e.path);
            }
            // Preserve the interrupted version, including subsequent manual edits.
            // Repeated recovery after another interruption remains idempotent.
            string interrupted=folder+"/interrupted-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(interrupted);
            for(int i=0;i<record.files.Length;i++)if(File.Exists(record.files[i].path))File.Copy(record.files[i].path,interrupted+"/"+i);
            File.Copy(journal,interrupted+"/paths.json");
            for(int i=0;i<record.files.Length;i++)
            {
                var e=record.files[i];
                if(e.existed)Copy(folder+"/before/"+i,e.path);
                else if(File.Exists(e.path))File.Delete(e.path);
            }
            Write(folder+"/rolled-back.txt",DateTime.UtcNow.ToString("O"));return true;
        }

        static bool Terminal(string folder)=>File.Exists(folder+"/committed.json")||File.Exists(folder+"/rolled-back.txt");
        static string Current(string operation)
        {
            string active=Active(operation);if(!File.Exists(active))return null;
            string id=File.ReadAllText(active);if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException("地形恢复指针损坏。");
            return Root+"/"+id;
        }
        static string Active(string operation)
        {
            if(string.IsNullOrEmpty(operation)||operation.Length>48||operation.Any(c=>!char.IsLetterOrDigit(c)&&c!='-'))throw new ArgumentException("发布操作标识无效。");
            return Root+"/"+operation+".active";
        }
        static string Relative(string path)
        {
            if(string.IsNullOrWhiteSpace(path))throw new InvalidDataException("恢复路径为空。");
            string root=Path.GetFullPath(".")+Path.DirectorySeparatorChar,full=Path.GetFullPath(path);
            if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("恢复路径超出工程。");
            string relative=full.Substring(root.Length).Replace('\\','/');
            if(relative.StartsWith(Root+"/",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("发布不能覆盖恢复记录自身。");
            return relative;
        }
        static void Copy(string source,string destination)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));string temp=destination+".publish-"+Guid.NewGuid().ToString("N");
            using(var input=File.OpenRead(source))using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){input.CopyTo(output);output.Flush(true);}
            Replace(temp,destination);
        }
        static void Write(string path,string value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+".tmp-"+Guid.NewGuid().ToString("N");
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
            {var bytes=System.Text.Encoding.UTF8.GetBytes(value);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
            Replace(temp,path);
        }
        static void Replace(string temp,string path){if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
    }
}
