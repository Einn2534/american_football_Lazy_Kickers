using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using LazyKickers.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LazyKickers.Save
{
    public sealed class FutureSaveException : IOException { public FutureSaveException() : base("新しい保存形式、または未対応の互換情報です。自動上書きしません。") {} }
    public sealed class SaveInspectionException : IOException { public SaveInspectionException(string message):base(message){} }
    [Serializable] public sealed class SaveEnvelope
    {
        public int schemaVersion=1;
        public int minimumReaderLevel=1;
        public string contentVersion="1.0.0", saveId, checksum;
        public long saveRevision;
        public GameState payload;
        public string[] preservedPreviousFiles=new string[0];
    }
    public static class SaveCodec
    {
        static readonly JsonSerializerSettings Settings=new JsonSerializerSettings {
            Culture=CultureInfo.InvariantCulture, DateParseHandling=DateParseHandling.None,
            TypeNameHandling=TypeNameHandling.None, MetadataPropertyHandling=MetadataPropertyHandling.Ignore,
            MissingMemberHandling=MissingMemberHandling.Ignore, MaxDepth=32
        };
        static JObject Parse(string text)
        {
            using(var reader=new JsonTextReader(new StringReader(text)) { DateParseHandling=DateParseHandling.None, MaxDepth=32 })
            {
                try
                {
                    var root=JObject.Load(reader,new JsonLoadSettings { DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error });
                    if(reader.Read()) throw new InvalidDataException("JSONの末尾に余分なデータがあります。");
                    return root;
                }
                catch(JsonReaderException) when(reader.Depth>=32) {throw new SaveInspectionException("保存解析の深さ上限に達しました。自動上書きしません。");}
            }
        }
        public static string Hash(string text)
        {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();
        }
        static long HeaderInteger(JObject root,string name,long fallback)
        {
            var token=root[name]; if(token==null)return fallback;
            if(token.Type!=JTokenType.Integer)throw new FutureSaveException();
            string raw=token.ToString(Formatting.None);
            if(long.TryParse(raw,NumberStyles.Integer,CultureInfo.InvariantCulture,out var value))return value;
            if(!raw.StartsWith("-",StringComparison.Ordinal))return long.MaxValue;
            throw new InvalidDataException("保存ヘッダー整数が範囲外です。");
        }
        static string HeaderString(JObject root,string name)
        {
            var token=root[name];if(token==null)return null;
            if(token.Type!=JTokenType.String)throw new InvalidDataException("保存ヘッダーの文字列が不正です。");
            return token.Value<string>();
        }
        public static bool IsFuture(string text,int supportedReaderLevel=1)
        {
            using(var reader=new JsonTextReader(new StringReader(text)) {DateParseHandling=DateParseHandling.None,MaxDepth=32})
            {
                try
                {
                    if(!reader.Read() || reader.TokenType!=JsonToken.StartObject)throw new InvalidDataException("保存ヘッダーがありません。");
                    var header=new JObject();
                    while(reader.Read())
                    {
                        if(reader.TokenType==JsonToken.EndObject && reader.Depth==0)break;
                        if(reader.TokenType!=JsonToken.PropertyName || reader.Depth!=1)continue;
                        string name=(string)reader.Value;
                        if(!reader.Read())throw new InvalidDataException("保存ヘッダーが途切れています。");
                        if(name=="schemaVersion" || name=="minimumReaderLevel" || name=="contentVersion")
                        {
                            if(reader.TokenType==JsonToken.StartObject || reader.TokenType==JsonToken.StartArray)throw new FutureSaveException();
                            header[name]=reader.Value==null?JValue.CreateNull():JToken.FromObject(reader.Value);
                            if(name=="schemaVersion" && HeaderInteger(header,name,0)>1)return true;
                            if(name=="minimumReaderLevel")
                            {
                                long level=HeaderInteger(header,name,1);
                                if(level>supportedReaderLevel)return true;
                            }
                            if(name=="contentVersion")
                            {
                                if(header[name].Type!=JTokenType.String)throw new FutureSaveException();
                                if(Version.TryParse(HeaderString(header,name),out var version) && version>new Version(1,0,0))return true;
                            }
                        }
                        else reader.Skip();
                    }
                    return false;
                }
                catch(JsonReaderException) when(reader.Depth>=32) {throw new SaveInspectionException("保存ヘッダーを安全な解析範囲で確認できません。");}
            }
        }
        public static string Encode(SaveEnvelope envelope,GameConfig config)
        {
            StateValidation.Validate(envelope.payload,config);
            var root=JObject.FromObject(envelope,JsonSerializer.Create(Settings));
            envelope.checksum=Hash(root["payload"].ToString(Formatting.None)); root["checksum"]=envelope.checksum;
            return root.ToString(Formatting.None);
        }
        public static SaveEnvelope Decode(string text,GameConfig config)
        {
            if(IsFuture(text,config.saveReaderLevel)) throw new FutureSaveException();
            var root=Parse(text);
            if(HeaderInteger(root,"schemaVersion",0)!=1 || HeaderInteger(root,"minimumReaderLevel",1)<1 || root["payload"]?.Type!=JTokenType.Object || root["saveRevision"]?.Type!=JTokenType.Integer) throw new InvalidDataException("保存の構造が不正です。");
            string checksum=HeaderString(root,"checksum");
            if(!string.Equals(checksum,Hash(root["payload"].ToString(Formatting.None)),StringComparison.Ordinal)) throw new InvalidDataException("保存のチェックサムが一致しません。");
            MigrateRawPayload((JObject)root["payload"]);
            var envelope=root.ToObject<SaveEnvelope>(JsonSerializer.Create(Settings));
            if(envelope.minimumReaderLevel<1 || envelope.contentVersion!="1.0.0" || !Guid.TryParse(envelope.saveId,out _) || envelope.saveRevision<1 || envelope.saveRevision==long.MaxValue) throw new InvalidDataException("保存ヘッダーが不正です。");
            if(envelope.preservedPreviousFiles==null) envelope.preservedPreviousFiles=new string[0];
            foreach(var hash in envelope.preservedPreviousFiles)
                if(hash==null || hash.Length!=64 || !System.Text.RegularExpressions.Regex.IsMatch(hash,"^[0-9a-f]{64}$")) throw new InvalidDataException("退避記録が不正です。");
            MigratePayload(envelope.payload);
            StateValidation.Validate(envelope.payload,config); return envelope;
        }
        // Runs after the checksum check: rewrites fields whose JSON type changed.
        static void MigrateRawPayload(JObject payload)
        {
            if(payload==null)return;
            // activeTactic was a string id ("balanced", "power_run", ...) before tactics became 0-5.
            var tactic=payload["activeTactic"];
            if(tactic!=null && tactic.Type!=JTokenType.Integer) payload["activeTactic"]=0;
            // The nine-node meta tree was replaced by prestigeNodes; its points return to the pool.
            payload.Remove("metaTiers");
            payload.Remove("milestonesPurchased");
            // Saves from before the star bank are converted in MigratePayload.
            if(payload["prestigeStars"]==null) payload["prestigeStars"]=-1;
        }
        static void MigratePayload(GameState state)
        {
            if(state==null)return;
            PadArray(ref state.paidHires,4);
            PadArray(ref state.levels,6);
            PadArray(ref state.leagues,GameState.LeagueCount,()=>new LeagueProgress());
            PadArray(ref state.roleUnlocked,4);
            PadArray(ref state.achievements,15);
            PadArray(ref state.tutorial,8,()=>new TutorialFlag());
            PadArray(ref state.roleTD,4);
            PadArray(ref state.seasonRoleTD,4);
            if(state.autoFlags==null) state.autoFlags=new bool[3];
            else PadArray(ref state.autoFlags,3);
            if(state.prestigeNodes==null) state.prestigeNodes=new int[PrestigeTree.NodeCount];
            else PadArray(ref state.prestigeNodes,PrestigeTree.NodeCount);
            // Legacy tiers become the three branch roots: A1 reward, B1 supply, C1 cash.
            if(state.rewardBonusTier>0 || state.supplyBonusTier>0 || state.cashBonusTier>0)
            {
                state.prestigeNodes[PrestigeTree.A1]=Math.Max(state.prestigeNodes[PrestigeTree.A1],state.rewardBonusTier);
                state.prestigeNodes[PrestigeTree.B1]=Math.Max(state.prestigeNodes[PrestigeTree.B1],state.supplyBonusTier);
                state.prestigeNodes[PrestigeTree.C1]=Math.Max(state.prestigeNodes[PrestigeTree.C1],state.cashBonusTier);
                state.rewardBonusTier=state.supplyBonusTier=state.cashBonusTier=0;
            }
            // Old points (lifetime-TD thresholds, EX bonuses) plus this season's clears become banked stars.
            // Levels already allocated stay: the bank covers them at the new rising costs.
            if(state.prestigeStars<0)
                state.prestigeStars=Math.Max(PrestigeTree.LegacyStars(state),
                    PrestigeTree.ValidShape(state.prestigeNodes) ? PrestigeTree.TotalCost(state.prestigeNodes) : 0);
            if(state.prestigeNodes.Length==PrestigeTree.NodeCount && !PrestigeTree.ValidAllocation(state,state.prestigeNodes))
                state.prestigeNodes=PrestigeTree.Sanitize(state,state.prestigeNodes);
            if(state.activeTactic<0) state.activeTactic=0;
            if(state.ruleClears==null) state.ruleClears=new int[SeasonRules.Count];
            else PadArray(ref state.ruleClears,SeasonRules.Count);
            if(state.offline!=null)
            {
                PadArray(ref state.offline.baseBuckets,300);
                PadArray(ref state.offline.tickBuckets,6000);
                PadArray(ref state.offline.touchdownBuckets,300);
            }
        }
        static void PadArray<T>(ref T[] array,int targetLength,Func<T> createDefault=null)
        {
            if(array==null || array.Length>=targetLength)return;
            var padded=new T[targetLength];
            Array.Copy(array,padded,array.Length);
            if(createDefault!=null)
                for(int i=array.Length;i<targetLength;i++) padded[i]=createDefault();
            array=padded;
        }
        public static GameState Clone(GameState state) => JsonConvert.DeserializeObject<GameState>(JsonConvert.SerializeObject(state,Settings),Settings);
    }
}
