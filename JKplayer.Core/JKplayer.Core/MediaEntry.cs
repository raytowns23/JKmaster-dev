using System.IO;

namespace JKplayer.Core;

public sealed class MediaEntry
{
	public required string MetadataPath { get; init; }

	public required MediaData Data { get; set; }

	public required string Revision { get; set; }

	public string VideoPath => Library.ResolveVideo(MetadataPath, Data.Media.RelativePath);

	public bool Online => File.Exists(VideoPath);

	public string Title => Data.Title;

	public string TagsText => string.Join(" · ", Data.Tags);

	public string Status
	{
		get
		{
			if (!Online)
			{
				return "离线 / 文件缺失";
			}
			if (!Data.Favorite)
			{
				return "已取消收藏";
			}
			return "★ 收藏";
		}
	}
}
