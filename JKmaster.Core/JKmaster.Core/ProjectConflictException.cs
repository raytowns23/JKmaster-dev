using System.IO;

namespace JKmaster.Core;

public sealed class ProjectConflictException : IOException
{
	public ProjectConflictException(string message)
		: base(message)
	{
	}
}
