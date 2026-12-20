using Xunit;
using Xunit.Abstractions;
namespace Terra.Tests.City;
public class Scratch3Tests
{
	private readonly ITestOutputHelper _o;
	public Scratch3Tests(ITestOutputHelper o) { _o = o; }
	[Fact] public void Names() { foreach (var n in typeof(Terra.Core.Localization).Assembly.GetManifestResourceNames()) _o.WriteLine("RES " + n); }
}
