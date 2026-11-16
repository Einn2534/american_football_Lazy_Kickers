using System.IO;
using System.Text;

namespace LazyKickers.Save
{
    public readonly struct SaveRead
    {
        public readonly string text,hash;
        public SaveRead(string text,string hash){this.text=text;this.hash=hash;}
    }
    public interface ISaveFiles
    {
        bool Exists(string path);
        string Read(string path);
        SaveRead ReadSnapshot(string path);
        string HashFile(string path);
        void WriteFlushed(string path,string text);
        void Replace(string source,string target,string backup);
        void Move(string source,string target);
        void Copy(string source,string target);
    }
    public sealed class PhysicalSaveFiles : ISaveFiles
    {
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        public bool Exists(string path) => File.Exists(path);
        public string Read(string path)=>ReadSnapshot(path).text;
        public SaveRead ReadSnapshot(string path)
        {
            byte[] bytes;
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(stream.Length>2*1024*1024)throw new SaveInspectionException("保存ファイルが解析上限を超えています。自動上書きしません。");
                bytes=new byte[(int)stream.Length];int offset=0;
                while(offset<bytes.Length){int read=stream.Read(bytes,offset,bytes.Length-offset);if(read==0)throw new SaveInspectionException("保存の読み取りが途中で終了しました。");offset+=read;}
            }
            int start=bytes.Length>=3 && bytes[0]==239 && bytes[1]==187 && bytes[2]==191?3:0;
            string text;
            try{text=Utf8.GetString(bytes,start,bytes.Length-start);}
            catch(DecoderFallbackException){throw new SaveInspectionException("保存の文字コードを確認できません。自動上書きしません。");}
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return new SaveRead(text,System.BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant());
        }
        public string HashFile(string path)
        {
            using(var stream=File.OpenRead(path)) using(var sha=System.Security.Cryptography.SHA256.Create())
                return System.BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
        }
        public void WriteFlushed(string path,string text)
        {
            byte[] bytes=Utf8.GetBytes(text);
            using(var stream=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None)) { stream.Write(bytes,0,bytes.Length); stream.Flush(true); }
        }
        public void Replace(string source,string target,string backup) => File.Replace(source,target,backup);
        public void Move(string source,string target) => File.Move(source,target);
        public void Copy(string source,string target) => File.Copy(source,target,false);
    }
}
