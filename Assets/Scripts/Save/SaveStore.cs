using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using LazyKickers.Core;
using Newtonsoft.Json;

namespace LazyKickers.Save
{
    public enum LoadStatus { New, Loaded, Recovered, Corrupt, Future, Unreadable }
    public enum WriteStatus { Saved, Failed, Uncertain }
    public sealed class LoadResult
    {
        public LoadStatus status;
        public GameState state;
        public string message;
    }
    public sealed class SaveStore : IDisposable
    {
        public readonly string DirectoryPath;
        readonly GameConfig config;
        readonly ISaveFiles files;
        readonly FileStream ownership;
        readonly string main,backup,temp;
        SaveEnvelope current,pending;
        string mainHash,pendingHash,corruptMainHash,corruptBackupHash;
        bool mainWasValid,saving,disposed;
        public bool CanWrite { get; private set; }
        public bool HasPending => pending!=null;
        public string Error { get; private set; }
        public string LastSuccessUtc { get; private set; }
        public long Revision => current?.saveRevision ?? 0;
        public string SaveId=>current?.saveId;
        public bool HasFiles => files.Exists(main) || files.Exists(backup);

        public SaveStore(string directory,GameConfig config,ISaveFiles files=null)
        {
            DirectoryPath=Path.GetFullPath(directory); this.config=config; this.files=files ?? new PhysicalSaveFiles();
            Directory.CreateDirectory(DirectoryPath);
            ownership=new FileStream(Path.Combine(DirectoryPath,"profile.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            main=Path.Combine(DirectoryPath,"save.json"); backup=Path.Combine(DirectoryPath,"save.bak"); temp=Path.Combine(DirectoryPath,"save.tmp");
        }
        public LoadResult Load()
        {
            EnsureOpen();
            current=null; mainWasValid=false; CanWrite=false; Error=null;corruptMainHash=corruptBackupHash=null;
            string primary=null,bak=null,bakHash=null; SaveEnvelope primaryEnvelope=null,bakEnvelope=null;
            bool futureMain=false,futureBackup=false,unknownMain=false,unknownBackup=false;
            mainHash=null;
            try { if(files.Exists(main)) {var read=files.ReadSnapshot(main);primary=read.text;mainHash=read.hash;futureMain=SaveCodec.IsFuture(primary,config.saveReaderLevel);if(!futureMain)primaryEnvelope=SaveCodec.Decode(primary,config); } }
            catch(FutureSaveException e) {futureMain=true;Error=e.Message;}
            catch(Exception e) when(Expected(e)) { Error=e.Message;if(KnownCorruption(e,primary)){corruptMainHash=mainHash;unknownMain=corruptMainHash==null;}else unknownMain=true; }
            try { if(files.Exists(backup)) {var read=files.ReadSnapshot(backup);bak=read.text;bakHash=read.hash;futureBackup=SaveCodec.IsFuture(bak,config.saveReaderLevel);if(!futureBackup)bakEnvelope=SaveCodec.Decode(bak,config); } }
            catch(FutureSaveException e) {futureBackup=true;Error=e.Message;}
            catch(Exception e) when(Expected(e)) { Error=e.Message;if(KnownCorruption(e,bak)){corruptBackupHash=bakHash;unknownBackup=corruptBackupHash==null;}else unknownBackup=true; }
            if(unknownBackup && primaryEnvelope?.preservedPreviousFiles?.Length>0 && bakHash==null)bakHash=ReadKnownHash(backup);
            if(futureMain || (futureBackup && !WasExplicitlyPreserved(primaryEnvelope,bakHash)))
                return new LoadResult { status=LoadStatus.Future,message="新しい保存形式です。既存ファイルを保全しています。" };
            if(unknownMain || (unknownBackup && !WasExplicitlyPreserved(primaryEnvelope,bakHash)))
                return new LoadResult {status=LoadStatus.Unreadable,message="保存の互換情報を確認できません。既存ファイルを保全して、保存場所を確認してください。"};
            if(primaryEnvelope!=null) { current=primaryEnvelope; mainWasValid=true; CanWrite=true; }
            else if(bakEnvelope!=null) { current=bakEnvelope; CanWrite=true; }
            if(current!=null)
            {
                LastSuccessUtc=current.payload.savedAtUtc; Error=null;
                return new LoadResult { status=mainWasValid?LoadStatus.Loaded:LoadStatus.Recovered,state=SaveCodec.Clone(current.payload),
                    message=mainWasValid?"保存データを確認しました。":"バックアップから復旧: "+current.payload.savedAtUtc };
            }
            if(!HasFiles) { CanWrite=true; return new LoadResult { status=LoadStatus.New,message="新しいプロフィールを開始できます。" }; }
            return new LoadResult { status=LoadStatus.Corrupt,message="保存データを読めません。既存ファイルを保全しています。" };
        }
        bool WasExplicitlyPreserved(SaveEnvelope envelope,string hash)
        {
            if(envelope?.preservedPreviousFiles==null || Array.IndexOf(envelope.preservedPreviousFiles,hash)<0) return false;
            foreach(var path in Directory.GetFiles(DirectoryPath,"preserved-"+hash+"-*"))
                try { if(files.HashFile(path)==hash) return true; } catch(Exception e) when(Expected(e)) { }
            return false;
        }
        public WriteStatus Save(GameState snapshot) => Commit(snapshot,false);
        public WriteStatus NewProfile(GameState snapshot) => Commit(snapshot,true);
        WriteStatus Commit(GameState snapshot,bool reset)
        {
            EnsureOpen();
            if(saving) { Error="保存中です。"; return WriteStatus.Failed; }
            if(HasPending) { if(reset) { Error="保留中の保存が確定していないため、新規プロフィールを作成できません。先に保留保存を確認してください。"; return WriteStatus.Failed; } return ResolvePending(); }
            if(!CanWrite && !reset) { Error="既存保存を保全中です。新規開始には確認が必要です。"; return WriteStatus.Failed; }
            saving=true;
            try
            {
                var preserved=reset?ArchiveExisting():current?.preservedPreviousFiles ?? new string[0];
                // 外部変更と未来形式を、置換前にも確認する。
                if(files.Exists(main))
                {
                    string hash=files.HashFile(main);
                    if(!reset && mainHash!=null && hash!=mainHash) throw new IOException("保存ファイルが外部で変更されました。上書きを中止します。");
                    if(!reset && hash!=corruptMainHash && SaveCodec.IsFuture(files.Read(main),config.saveReaderLevel)) throw new FutureSaveException();
                }
                if(!reset && files.Exists(backup))
                {
                    string backupHash=files.HashFile(backup);
                    if(backupHash==corruptBackupHash)Preserve(backup);
                    else if(!WasExplicitlyPreserved(current,backupHash))
                    {
                        try { if(SaveCodec.IsFuture(files.Read(backup),config.saveReaderLevel)) throw new FutureSaveException(); }
                        catch(JsonException) { }
                        catch(System.Text.DecoderFallbackException) { }
                    }
                }
                // Only profiles with a permanent bonus require a reader that preserves it.
                bool treeBonus = PrestigeTree.TotalCost(snapshot.prestigeNodes) > 0 || snapshot.exFirstClearMask != 0
                    || snapshot.prestigeStars > 0;
                int minimumLevel = treeBonus
                    ? GameConfig.StarBankReaderLevel
                    : Math.Min(config.saveReaderLevel, GameConfig.SeasonBonusReaderLevel - 1);
                var envelope=new SaveEnvelope { minimumReaderLevel=minimumLevel,saveId=reset?Guid.NewGuid().ToString("N"):current?.saveId ?? Guid.NewGuid().ToString("N"),
                    saveRevision=reset?1:Revision+1,payload=SaveCodec.Clone(snapshot),preservedPreviousFiles=preserved };
                IncomeSamples.FreezeRate(envelope.payload.offline);
                string encoded=SaveCodec.Encode(envelope,config);
                files.WriteFlushed(temp,encoded);
                var verified=SaveCodec.Decode(files.Read(temp),config);
                if(verified.saveId!=envelope.saveId || verified.saveRevision!=envelope.saveRevision || verified.checksum!=envelope.checksum) throw new InvalidDataException("一時保存の検証に失敗しました。");
                pending=verified; pendingHash=SaveCodec.Hash(encoded);
                try
                {
                    if(files.Exists(main))
                    {
                        // 破損本体を正常バックアップへ昇格させない。
                        if(!mainWasValid && !reset) Preserve(main);
                        files.Replace(temp,main,mainWasValid || reset?backup:null);
                    }
                    else files.Move(temp,main);
                }
                catch(Exception e) when(Expected(e)) { Error=e.Message; return ResolvePending(); }
                ConfirmPending(); return WriteStatus.Saved;
            }
            catch(Exception e) when(Expected(e)) { Error="保存できません。再試行: "+e.Message; return WriteStatus.Failed; }
            finally { saving=false; }
        }
        public WriteStatus ResolvePending()
        {
            EnsureOpen();
            if(pending==null) return WriteStatus.Failed;
            try
            {
                if(files.Exists(main))
                {
                    var snapshot=files.ReadSnapshot(main);string hash=snapshot.hash;
                    if(hash==pendingHash) { SaveCodec.Decode(snapshot.text,config); ConfirmPending(); return WriteStatus.Saved; }
                    if(hash!=mainHash) { Error="保存の確定を確認できません。ファイルを保全して再試行してください。"; return WriteStatus.Uncertain; }
                }
                else if(mainHash!=null) { Error="保存の確定を確認できません。再試行してください。"; return WriteStatus.Uncertain; }
                pending=null; pendingHash=null; Error="保存できません。再試行してください。"; return WriteStatus.Failed;
            }
            catch(Exception e) when(Expected(e)) { Error="保存の確定を確認できません。再試行: "+e.Message; return WriteStatus.Uncertain; }
        }
        void ConfirmPending()
        {
            current=pending; mainHash=pendingHash; pending=null; pendingHash=null; mainWasValid=true; CanWrite=true;
            corruptMainHash=corruptBackupHash=null;
            LastSuccessUtc=current.payload.savedAtUtc; Error=null;
        }
        string[] ArchiveExisting()
        {
            var hashes=new List<string>();
            foreach(var path in new[] {main,backup}) if(files.Exists(path)) hashes.Add(Preserve(path));
            return hashes.ToArray();
        }
        string Preserve(string path)
        {
            string hash=files.HashFile(path);
            foreach(var existing in Directory.GetFiles(DirectoryPath,"preserved-"+hash+"-*"))if(files.HashFile(existing)==hash)return hash;
            string destination=Path.Combine(DirectoryPath,"preserved-"+hash+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff")+"-"+Guid.NewGuid().ToString("N")+".json");
            files.Copy(path,destination);
            if(files.HashFile(destination)!=hash) throw new IOException("退避ファイルの検証に失敗しました。");
            return hash;
        }
        public GameState ReadCommittedState() => current==null?null:SaveCodec.Clone(current.payload);
        static bool Expected(Exception e) => e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is JsonException || e is ArgumentException || e is OverflowException || e is CryptographicException;
        static bool KnownCorruption(Exception error,string text)=>(error is InvalidDataException) || (text!=null && error is JsonException);
        string ReadKnownHash(string path) {try{return files.HashFile(path);}catch(Exception e) when(Expected(e)){return null;}}
        void EnsureOpen() { if(disposed) throw new ObjectDisposedException(nameof(SaveStore)); }
        public void Dispose() { if(disposed) return; disposed=true; ownership.Dispose(); }
    }
}
