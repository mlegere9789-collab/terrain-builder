using System.Collections.Generic;
using System.Linq;

namespace Terra.IO;

public sealed class FbxNode
{
	public string Name = "";

	public List<object> Props = new List<object>();

	public List<FbxNode> Kids = new List<FbxNode>();

	public FbxNode(string name, params object[] props)
	{
		Name = name;
		Props.AddRange(props);
	}

	public FbxNode Add(FbxNode k)
	{
		Kids.Add(k);
		return this;
	}

	public FbxNode? Child(string n)
	{
		string i = n;
		return Kids.FirstOrDefault((FbxNode k) => k.Name == i);
	}

	public IEnumerable<FbxNode> Children(string n)
	{
		string i = n;
		return Kids.Where((FbxNode k) => k.Name == i);
	}
}
