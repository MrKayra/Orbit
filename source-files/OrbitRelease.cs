using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
namespace OrbitMenu;
internal static class OrbitRelease
{
    internal static volatile string Status="Source   MrKayra/Orbit   •   Stable releases";
    internal static readonly string Local=typeof(OrbitRelease).Assembly.GetName().Version!.ToString(3);
    internal static volatile string NotesVersion=Local,Notes=LoadNotes();
    internal static bool Busy=>Volatile.Read(ref busy)!=0;
    internal static volatile bool HasChecked, LauncherWarning=false;
    private static string LoadNotes(){
        using var stream=typeof(OrbitRelease).Assembly.GetManifestResourceStream("Orbit.ReleaseNotes");
        if(stream==null)return "No release notes available.";
        using var reader=new StreamReader(stream);return Plain(reader.ReadToEnd());
    }
    private static string Plain(string value)=>string.Join("\n",value.Replace("**","").Replace("\r","").Split('\n').Where(l=>!l.StartsWith("| ---")).Select(l=>l.StartsWith("#")?l.TrimStart('#',' '):l.StartsWith("|")?l.Trim('|',' ').Replace(" | ","  →  "):l));
    // The release already published when same-tag support shipped predates this updater.
    // Ignore it even on a clean install that has no local receipt yet.
    private const string Legacy37="sha256:c7e5bab451d2cb3f1a1bc923500c8b9dd7a4efe25dd80b13ecf8b38de0558d37";
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static string FileDigest(string file){
        using var stream=File.OpenRead(file);
        using var hash=SHA256.Create();
        return Convert.ToHexString(hash.ComputeHash(stream));
    }
    private static string Receipt(string file)=>file+".release";
    private static void Remember(string file,string archive,string plugin,long created){
        var tmp=Receipt(file)+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllLines(tmp,new[]{archive,plugin,created.ToString(System.Globalization.CultureInfo.InvariantCulture)});
            File.Move(tmp,Receipt(file),true);
        }catch(IOException){}catch(UnauthorizedAccessException){}
        finally{try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    private static volatile bool restartPending;
    private static int busy, popup;
    internal static volatile bool Unchanged;
    internal static volatile int Progress=-1;
    internal static bool TakePopup()=>Interlocked.Exchange(ref popup,0)!=0;
    private static void Notify(bool startup){
        if(startup)Interlocked.Exchange(ref popup,1);
    }
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static async Task<byte[]> Download(HttpClient client,Uri url,long expected){
        const int limit=128*1024*1024;
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var token=timeout.Token;
        using var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        long length=response.Content.Headers.ContentLength??expected;
        if(length>limit)throw new InvalidDataException("Installer exceeds 128 MB.");
        using var input=await response.Content.ReadAsStreamAsync(token);
        using var output=new MemoryStream(length>0?(int)length:0);
        var buffer=new byte[81920];
        int count;
        while((count=await input.ReadAsync(buffer,0,buffer.Length,token))>0){
            if(output.Length+count>limit)throw new InvalidDataException("Installer exceeds 128 MB.");
            output.Write(buffer,0,count);
            if(length>0)Progress=5+(int)Math.Min(85,85*output.Length/length);
        }
        if(length>0&&length!=output.Length)throw new InvalidDataException("Incomplete installer download.");
        return output.ToArray();
    }
    internal static void Start(string file,bool install,bool startup=false){
        if(Interlocked.Exchange(ref busy,1)!=0)return;
        Unchanged=false;HasChecked=true;Progress=0;Status="Checking for updates...";
        Task.Run(async ()=>{
            try{Status=await Check(file,install,startup);}
            catch(Exception e){Status="Update stopped. "+e.GetBaseException().Message;}
            finally{if(Progress!=100)Progress=-1;Interlocked.Exchange(ref busy,0);}
        });
    }
    private static async Task<string> Check(string file,bool install,bool startup){
        if(!OperatingSystem.IsWindows())return "Updates require Windows.";
        using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(90),MaxResponseContentBufferSize=128*1024*1024};
        client.DefaultRequestHeaders.UserAgent.ParseAdd("OrbitMenu/"+typeof(OrbitRelease).Assembly.GetName().Version!.ToString(3));
        return await Fetch(client,file,install,startup);
    }
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    internal static async Task<string> Fetch(HttpClient client,string file,bool install,bool startup=false){
        using var data=JsonDocument.Parse(await client.GetByteArrayAsync("https://api.github.com/repos/MrKayra/Orbit/releases/latest"));
        var release=data.RootElement;
        if(!Version.TryParse(release.GetProperty("tag_name").GetString()?.TrimStart('v','V'),out var version)||version.Build<0||version.Revision>=0)return "Unsupported release tag.";
        if(version>=Version.Parse(Local)&&release.TryGetProperty("body",out var body)&&body.GetString() is string notes&&!string.IsNullOrWhiteSpace(notes)){
            Notes=Plain(notes);NotesVersion=version.ToString();
        }
        var local=Version.Parse(Local);
        if(version<local)return "Orbit is up to date.";
        var same=version==local;
        if(!File.Exists(file)||Path.GetFileName(file)!="OrbitMenu.dll")return "Installed plugin path unavailable.";
        var name=$"Orbit-{version}-Automatic-Installer.zip";
        var asset=release.GetProperty("assets").EnumerateArray().FirstOrDefault(a=>a.GetProperty("name").GetString()==name);
        if(asset.ValueKind!=JsonValueKind.Object||!asset.TryGetProperty("digest",out var hash)||hash.ValueKind!=JsonValueKind.String)
            return "Installer unavailable. Try again after the upload finishes.";
        string digest=hash.GetString()!.ToLowerInvariant();
        var url=new Uri(asset.GetProperty("browser_download_url").GetString()!);
        if(url.Scheme!="https"||url.Host!="github.com"||!url.AbsolutePath.StartsWith("/MrKayra/Orbit/releases/download/",StringComparison.OrdinalIgnoreCase)||!url.AbsolutePath.EndsWith("/"+name,StringComparison.Ordinal)||digest.Length!=71||!digest.StartsWith("sha256:",StringComparison.Ordinal)||!digest.Skip(7).All(Uri.IsHexDigit))return "Missing trusted release URL or SHA-256.";
        var diskVersion=System.Reflection.AssemblyName.GetAssemblyName(file).Version!;
        if(Version.Parse(diskVersion.ToString(3))>local||restartPending)return "Update ready. Restart Among Us.";
        if(same&&Local=="3.47.37"&&digest is Legacy37 or "sha256:5dcbdb4a892ac41b8a8ca4677ce854059e33a9c2400d45ef5e054540668812cb" or "sha256:c682511ce4bcfbc22ce0441ed32936ec2b1e54354be90752fc987837ac359709")return "Orbit is up to date.";
        long created=asset.TryGetProperty("created_at",out var stamp)&&stamp.ValueKind==JsonValueKind.String&&stamp.TryGetDateTimeOffset(out var date)?date.UtcTicks:0;
        var previous=FileDigest(file);
        if(same&&File.Exists(Receipt(file))){
            var receipt=File.ReadAllLines(Receipt(file));
            if(receipt.Length==3&&receipt[1]==previous){
                if(receipt[0]==digest)return "Orbit is up to date.";
                if(created>0&&long.TryParse(receipt[2],out var last)&&created<last)return "Ignoring older release data.";
            }
        }
        if(!install&&!same){Notify(startup);return $"Orbit {version} is available.";}
        Progress=5;
        if(install)Notify(startup);
        Status=same?$"Checking Orbit {version} for changes...":$"Orbit {version} available. Downloading...";
        var bytes=await Download(client,url,asset.TryGetProperty("size",out var size)?size.GetInt64():0);
        Progress=91;Status="Verifying installer...";
        if(!string.Equals("sha256:"+Convert.ToHexString(SHA256.HashData(bytes)),digest,StringComparison.OrdinalIgnoreCase))return "Archive hash mismatch.";
        using var zip=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read);
        var root=Environment.Is64BitProcess?"install":"install-x86";
        var entry=zip.GetEntry(root+"/BepInEx/plugins/OrbitMenu/OrbitMenu.dll");
        if(entry==null||entry.Length is <=0 or >16777216)return "Unsupported plugin package.";
        using var manifest=JsonDocument.Parse(zip.GetEntry("Package.json")!.Open());
        var info=manifest.RootElement;
        var dll=new byte[entry.Length];using(var stream=entry.Open()){
            int at=0;while(at<dll.Length){int count=stream.Read(dll,at,dll.Length-at);if(count<=0)throw new EndOfStreamException();at+=count;}
        }
        Progress=95;Status="Verifying plugin...";
        var pluginHash=Convert.ToHexString(SHA256.HashData(dll));
        if(info.GetProperty("PluginVersion").GetString()!=version.ToString()||!string.Equals(info.GetProperty("PluginSHA256").GetString(),pluginHash,StringComparison.OrdinalIgnoreCase))return "Plugin metadata mismatch.";
        if(previous==pluginHash){
            Remember(file,digest,pluginHash,created);
            Unchanged=true;Progress=100;return "Orbit is up to date.";
        }
        if(!install){Notify(startup);return $"A revised Orbit {version} build is available.";}
        Progress=98;Status="Installing Orbit "+version+"...";
        var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(tmp,dll);
            var id=System.Reflection.AssemblyName.GetAssemblyName(tmp);
            if(id.Name!="OrbitMenu"||id.Version?.ToString(3)!=version.ToString())return "Unexpected plugin identity.";
            if(diskVersion>id.Version||FileDigest(file)!=previous)return "Installed plugin changed. Restart Among Us.";
            File.Replace(tmp,file,file+".bak");
            restartPending=true;Progress=100;
            Remember(file,digest,pluginHash,created);
            return $"Orbit {version} installed. Restart to refresh launcher and shortcuts.";
        }finally{File.Delete(tmp);}
    }
}
