$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/Factories/MessageFactory.cs'))
function Member($name){$start=$source.IndexOf($name);$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1;while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++};$source.Substring($start,$end-$start)}
$stub=@'
using System;using System.Threading.Tasks;
public class StorageFile{public string FileType=".heic",ContentType="image/heic";public int Opens;public Props Properties=new Props();public Task<Stream> OpenReadAsync(){Opens++;throw new Exception("Unsupported phone decoder");}public Task<InputFileGenerated> ToGeneratedAsync(ConversionType type=ConversionType.Copy,string args=null){if(type!=ConversionType.Copy)throw new Exception("Original went through thumbnail/compression");return Task.FromResult(new InputFileGenerated());}}
public class Stream:IDisposable{public void Dispose(){}}public class BitmapDecoder{public int FrameCount=1;public static Task<BitmapDecoder> CreateAsync(Stream s)=>Task.FromResult(new BitmapDecoder());}
public class Props{public Task<Music> GetMusicPropertiesAsync()=>Task.FromResult(new Music());}public class Music{public TimeSpan Duration;public string Title="",AlbumArtist="",Artist="";}
public class BitmapEditState{}public static class ImageHelper{public static Task<Size> GetScaleAsync(StorageFile f,BitmapEditState editState=null)=>throw new Exception("Unsupported image scaling");}public struct Size{public int Width,Height;}
public enum ConversionType{Copy,Compress,DocumentThumbnail}public static class JsonConvert{public static string SerializeObject(object o)=>"";}
public class InputFile{}public class InputFileGenerated:InputFile{}public class InputThumbnail{public InputThumbnail(InputFile file,int w,int h){}}
public class FormattedText{}public class InputMessageContent{}public class FileType{}public class FileTypeDocument:FileType{}public class FileTypePhoto:FileType{}public class FileTypeSticker:FileType{}public class FileTypeAudio:FileType{}
public class InputDocument{public InputFile File;public InputThumbnail Thumb;public InputDocument(InputFile f,InputThumbnail t,bool disable){File=f;Thumb=t;}}public class InputMessageDocument:InputMessageContent{public InputDocument Document;public FormattedText Caption;public InputMessageDocument(InputDocument d,FormattedText c){Document=d;Caption=c;}}
public class InputPhoto{public InputPhoto(InputFile f,InputThumbnail t,object s,int[] ids,int w,int h){}}public class InputMessagePhoto:InputMessageContent{public InputMessagePhoto(InputPhoto p,FormattedText c,bool b,MessageSelfDestructTypeTimer ttl,bool c2){}}public class MessageSelfDestructTypeTimer{public MessageSelfDestructTypeTimer(int n){}}
public class InputSticker{public InputSticker(InputFile f,object t,int w,int h){}}public class InputMessageSticker:InputMessageContent{public InputMessageSticker(InputSticker s,string e){}}
public class InputAudio{public InputAudio(InputFile f,InputThumbnail t,int d,string title,string artist){}}public class InputMessageAudio:InputMessageContent{public InputMessageAudio(InputAudio a,FormattedText c){}}
public static class FileIO{public static Task<object> ReadBufferAsync(StorageFile f)=>throw new Exception("Unneeded buffer read");}public static class WebPImage{public static Image DecodeFromBuffer(object b)=>new Image();}public class Image{public int PixelWidth=>1;public int PixelHeight=>1;}
public class InputMessageFactory{public InputFile InputFile;public FileType Type;public Func<InputFile,FormattedText,InputMessageContent> Delegate;}
public class PhotoFactoryProbe{
'@
$checks=@'
 public static void Run(){RunAsync().GetAwaiter().GetResult();}
 static async Task RunAsync(){var p=new PhotoFactoryProbe();foreach(bool asFile in new[]{true,false}){var file=new StorageFile();var factory=await p.CreatePhotoAsync(file,asFile);var caption=new FormattedText();var input=factory.Delegate(factory.InputFile,caption) as InputMessageDocument;if(input==null||!ReferenceEquals(input.Caption,caption)||input.Document.Thumb!=null||file.Opens!=(asFile?0:1))throw new Exception("Original/fallback file depends on image decoder or loses caption");}}
}
'@
Add-Type -TypeDefinition ($stub+(Member 'public async Task<InputMessageFactory> CreatePhotoAsync(')+(Member 'public async Task<InputMessageFactory> CreateDocumentAsync(')+$checks)
[PhotoFactoryProbe]::Run()
'PASS: real photo/document factories send original and decoder-fallback files without image scaling, thumbnail generation or caption loss.'
