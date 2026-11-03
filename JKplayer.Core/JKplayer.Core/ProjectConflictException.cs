using System.IO;

namespace JKplayer.Core;

public sealed class ProjectConflictException : IOException
{
	public ProjectConflictException(string message)
		: base(message)
	{
	}
}
