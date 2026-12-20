using System;
using System.IO;
using System.Linq;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

public class EnvCacheTests
{
	private static EnvCacheEntry Entry(string provider, string url, string body = "{\"a\":1}", string when = "2026-12-01T10:00:00Z")
	{
		return new EnvCacheEntry { ProviderId = provider, Url = url, Body = body, RetrievedUtc = when };
	}

	[Fact]
	public void PutThenGetGivesTheSameEntry()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			EnvCacheEntry e = Entry("p", "https://api.open-meteo.com/v1/forecast?latitude=1&longitude=2");
			c.Put(e);
			Assert.True(c.TryGet("p", e.Url, out EnvCacheEntry got));
			Assert.Equal(e.Body, got.Body);
			Assert.Equal(new DateTime(2026, 12, 1, 10, 0, 0), got.Retrieved);
			Assert.Equal(1, c.Count());
		}
	}

	[Fact]
	public void TheOrderOfTheParametersDoesNotChangeTheKey()
	{
		string a = EnvCache.Key("p", "https://x.example/a?b=1&a=2");
		string b = EnvCache.Key("p", "https://X.example/a?a=2&b=1");
		Assert.Equal(a, b);
		Assert.NotEqual(a, EnvCache.Key("q", "https://x.example/a?b=1&a=2"));
		Assert.NotEqual(a, EnvCache.Key("p", "https://x.example/a?b=1&a=3"));
		Assert.Matches("^[0-9a-f]{64}$", a);
	}

	[Fact]
	public void ADifferentRequestIsAMiss()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			c.Put(Entry("p", "https://x.example/a?b=1"));
			Assert.False(c.TryGet("p", "https://x.example/a?b=2", out _));
			Assert.False(c.TryGet("q", "https://x.example/a?b=1", out _));
		}
	}

	[Fact]
	public void ACorruptFileIsIgnoredAndRemoved()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			string url = "https://x.example/a?b=1";
			c.Put(Entry("p", url));
			string file = Directory.GetFiles(d.Path, "*.json", SearchOption.AllDirectories).Single();
			File.WriteAllText(file, "{ this is not json");
			Assert.False(c.TryGet("p", url, out _));
			Assert.False(File.Exists(file));
		}
	}

	[Fact]
	public void AFileThatBelongsToAnotherRequestIsRefused()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			string url = "https://x.example/a?b=1";
			c.Put(Entry("p", url));
			string file = Directory.GetFiles(d.Path, "*.json", SearchOption.AllDirectories).Single();
			File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(Entry("p", "https://x.example/other")));
			Assert.False(c.TryGet("p", url, out _));
		}
	}

	[Theory]
	[InlineData("{\"Format\":2,\"ProviderId\":\"p\",\"Url\":\"https://x.example/a?b=1\",\"RetrievedUtc\":\"2026-12-01T10:00:00Z\",\"Status\":200,\"Body\":\"x\"}")]
	[InlineData("{\"Format\":1,\"ProviderId\":\"p\",\"Url\":\"https://x.example/a?b=1\",\"RetrievedUtc\":\"yesterday\",\"Status\":200,\"Body\":\"x\"}")]
	[InlineData("{\"Format\":1,\"ProviderId\":\"p\",\"Url\":\"https://x.example/a?b=1\",\"RetrievedUtc\":\"2026-12-01T10:00:00Z\",\"Status\":200,\"Body\":\"\"}")]
	[InlineData("null")]
	public void AnEntryOfAnotherFormatOrWithBadFieldsIsAMiss(string content)
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			string url = "https://x.example/a?b=1";
			c.Put(Entry("p", url));
			string file = Directory.GetFiles(d.Path, "*.json", SearchOption.AllDirectories).Single();
			File.WriteAllText(file, content);
			Assert.False(c.TryGet("p", url, out _));
		}
	}

	[Fact]
	public void PutReplacesAndLeavesNoTemporaryFile()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			string url = "https://x.example/a?b=1";
			c.Put(Entry("p", url, "one"));
			c.Put(Entry("p", url, "two"));
			Assert.True(c.TryGet("p", url, out EnvCacheEntry e));
			Assert.Equal("two", e.Body);
			Assert.Empty(Directory.GetFiles(d.Path, "*.tmp", SearchOption.AllDirectories));
			Assert.Equal(1, c.Count());
		}
	}

	[Fact]
	public void PruneRemovesTheOldestFirstUntilTheLimitFits()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			string big = new string('x', 2000);
			for (int i = 0; i < 5; i++)
			{
				c.Put(Entry("p", "https://x.example/a?i=" + i, big, "2026-12-0" + (i + 1) + "T10:00:00Z"));
			}
			long total = c.SizeBytes();
			Assert.True(total > 10000);
			int removed = c.Prune(total - 1);
			Assert.Equal(1, removed);
			Assert.False(c.TryGet("p", "https://x.example/a?i=0", out _));
			Assert.True(c.TryGet("p", "https://x.example/a?i=4", out _));
			Assert.Equal(0, c.Prune(long.MaxValue));
			int more = c.Prune(0);
			Assert.Equal(4, more);
			Assert.Equal(0, c.Count());
		}
	}

	[Fact]
	public void ClearRemovesEverythingAndTheEmptyFolders()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			for (int i = 0; i < 4; i++)
			{
				c.Put(Entry("p", "https://x.example/a?i=" + i));
			}
			Assert.Equal(4, c.Clear());
			Assert.Equal(0, c.Count());
			Assert.Empty(Directory.GetDirectories(d.Path));
			Assert.Equal(0, c.Clear());
		}
	}

	[Fact]
	public void ListGivesTheEntriesOldestFirst()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			c.Put(Entry("p", "https://x.example/a?i=2", "b", "2026-12-03T10:00:00Z"));
			c.Put(Entry("p", "https://x.example/a?i=1", "b", "2026-12-01T10:00:00Z"));
			Assert.Equal(new[] { "2026-12-01T10:00:00Z", "2026-12-03T10:00:00Z" }, c.List().Select(e => e.RetrievedUtc));
		}
	}

	[Fact]
	public void AFolderThatDoesNotExistYetIsEmptyNotAnError()
	{
		EnvCache c = new EnvCache(Path.Combine(Path.GetTempPath(), "terra-env-none-" + Guid.NewGuid().ToString("N")));
		Assert.Equal(0, c.Count());
		Assert.Equal(0, c.SizeBytes());
		Assert.Equal(0, c.Clear());
		Assert.False(c.TryGet("p", "https://x.example/a", out _));
	}

	[Fact]
	public void TheDefaultFolderIsInTheUserProfileNotInTheDocument()
	{
		string f = EnvCache.DefaultFolder();
		Assert.EndsWith(Path.Combine("TerrainBuilder", "envcache"), f);
		Assert.Equal(f, new EnvCache("").Folder);
		Assert.Equal(f, new EnvCache(null).Folder);
	}

	[Fact]
	public void TheStampIsTheInvariantUtcForm()
	{
		Assert.Equal("2026-12-20T10:00:00Z", EnvCacheEntry.Stamp(Fx.Now));
		DateTime local = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Local);
		Assert.Equal(local.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture), EnvCacheEntry.Stamp(local));
	}

	[Fact]
	public void Remove_DeletesOneEntry()
	{
		using (TempDir d = new TempDir())
		{
			EnvCache c = new EnvCache(d.Path);
			c.Put(Entry("p", "https://x.example/a?i=1"));
			c.Put(Entry("p", "https://x.example/a?i=2"));
			c.Remove("p", "https://x.example/a?i=1");
			Assert.Equal(1, c.Count());
			c.Remove("p", "https://x.example/a?i=9");
			Assert.Equal(1, c.Count());
		}
	}
}
