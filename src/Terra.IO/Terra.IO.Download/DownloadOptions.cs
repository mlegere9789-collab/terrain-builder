using System;

namespace Terra.IO.Download;

public sealed class DownloadOptions
{
	public int MaxAttempts { get; set; } = 5;


	public TimeSpan BackoffBase { get; set; } = TimeSpan.FromSeconds(1.0);


	public TimeSpan BackoffMax { get; set; } = TimeSpan.FromSeconds(60.0);


	public double MaxRequestsPerSecond { get; set; } = 0.8;


	public long MaxBytesPerSecond { get; set; }

	public bool AllowInsecureHttp { get; set; }

	public bool Offline { get; set; }

	public string UserAgent { get; set; } = new IgnServiceOptions().UserAgent;


	public int BufferSize { get; set; } = 65536;

}
