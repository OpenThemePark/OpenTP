using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using OpenTP;

public partial class LevelLoader
{
	// WAD streams and Godot resources stay on the main thread. Only detached
	// byte arrays enter the workers. Source hashes include mod overrides.
	private sealed record TextureJobs(List<(string Name,string Path,byte[]? Bytes)> Jobs,
		TextureData?[] Decoded, TextureAlpha[] Alphas, string CacheDir);

	private Dictionary<string, ImageTexture> DecodeTextureBatch(string[] files,
		Dictionary<string, ImageTexture>? existing)
	{
		var batch = ReadTextureJobs(files, existing);
		DecodeTextureJobs(batch);
		return CreateTextures(batch);
	}

	private TextureJobs ReadTextureJobs(string[] files, Dictionary<string, ImageTexture>? existing)
	{
		var paths = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
		var jobs = new List<(string Name,string Path,byte[]? Bytes)>();
		foreach (var f in files)
		{
			string ext = Path.GetExtension(f).ToLowerInvariant();
			if (ext is not (".webp" or ".png" or ".tga" or ".fsh" or ".wct")) continue;
			string name = Path.GetFileNameWithoutExtension(f);
			if (existing?.ContainsKey(name) == true) continue;
			if (ext != ".webp" && paths.Contains(Path.ChangeExtension(f,".webp"))) continue;
			byte[]? bytes = null;
			if (ext is ".fsh" or ".wct" && !paths.Contains(Path.ChangeExtension(f,".png"))
				&& !paths.Contains(Path.ChangeExtension(f,".tga")))
			{
				try { bytes = _fs.ReadAllBytes(f); }
				catch (IOException) { /* standard loader handles missing assets */ }
			}
			jobs.Add((name,f,bytes));
		}
		var decoded = new TextureData?[jobs.Count];
		var alphas = new TextureAlpha[jobs.Count];
		string dir = ProjectSettings.GlobalizePath("user://cache/texture-v1");
		try { Directory.CreateDirectory(dir); }
		catch (Exception e) when (e is IOException or UnauthorizedAccessException) { dir = ""; }
		return new TextureJobs(jobs, decoded, alphas, dir);
	}

	private static void DecodeTextureJobs(TextureJobs batch)
	{
		var (jobs, decoded, alphas, dir) = batch;
		void Decode(int i)
		{
			if (jobs[i].Bytes is not {} bytes) return;
			try
			{
				var data = DecodeCached(bytes,dir);
				alphas[i] = TextureAlpha.Classify(data.Data,bytes.AsSpan().StartsWith("SHPI"u8));
				decoded[i] = data;
			}
			catch (Exception) { /* standard loader below reports a path and tries fallback */ }
		}
		if (jobs.Count >= 12)
			Parallel.For(0,jobs.Count,new ParallelOptions { MaxDegreeOfParallelism = 4 },Decode);
		else for (int i=0;i<jobs.Count;i++) Decode(i);
	}

	private Dictionary<string, ImageTexture> CreateTextures(TextureJobs batch)
	{
		var (jobs, decoded, alphas, _) = batch;
		var result = new Dictionary<string, ImageTexture>(StringComparer.OrdinalIgnoreCase);
		for (int i=0;i<jobs.Count;i++)
		{
			var job = jobs[i];
			ImageTexture? texture;
			if (decoded[i] is {} t)
			{
				texture = TexturePack.Replace(job.Path,t.Width,t.Height,t.Data);
				if (texture == null)
				{
					using var image = Image.CreateFromData(t.Width,t.Height,false,Image.Format.Rgba8,t.Data);
					texture = ImageTexture.CreateFromImage(image);
				}
				SurfaceMaterials.Tag(texture,alphas[i]);
			}
			else texture = Path.GetExtension(job.Path).ToLowerInvariant() is ".webp" or ".png" or ".tga"
				? TpiLoader.LoadTgaTexture(job.Path) : TpiLoader.LoadTexture(job.Path);
			if (texture != null) result[job.Name] = texture;
		}
		return result;
	}

	private static TextureData DecodeCached(byte[] bytes,string dir)
	{
		string path = dir.Length == 0 ? "" : Path.Combine(dir,Convert.ToHexString(SHA256.HashData(bytes)));
		if (path.Length > 0 && File.Exists(path))
		{
			try
			{
				using var reader = new BinaryReader(File.OpenRead(path));
				int w = reader.ReadInt32(), h = reader.ReadInt32();
				if (w is > 0 and <= 4096 && h is > 0 and <= 4096 && reader.BaseStream.Length == 40L + w*h*4)
				{
					var hash = reader.ReadBytes(32);
					var pixels = reader.ReadBytes(w*h*4);
					if (SHA256.HashData(pixels).AsSpan().SequenceEqual(hash)) return new TextureData(w,h,pixels);
				}
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
		}
		var data = bytes.AsSpan().StartsWith("SHPI"u8) ? new ShpiFile(bytes).Data :
			new TextureFile(new MemoryStream(bytes,false)).Data;
		if (path.Length == 0) return data;
		string tmp = path + "." + Guid.NewGuid().ToString("N");
		try
		{
			using (var writer = new BinaryWriter(File.Create(tmp)))
			{
				writer.Write(data.Width);
				writer.Write(data.Height);
				writer.Write(SHA256.HashData(data.Data));
				writer.Write(data.Data);
			}
			File.Move(tmp,path,true);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
		}
		return data;
	}
}
