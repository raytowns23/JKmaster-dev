using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using JKmaster.Core;
using Microsoft.Win32;

namespace JKmaster;

public sealed class MainWindow : Window
{
	private readonly ProjectStore projects = new ProjectStore(DataRoot);

	private Library library = new Library(DataRoot);

	private readonly List<MediaEntry> entries = new List<MediaEntry>();

	private readonly ListBox list = new ListBox();

	private readonly TextBox search = new TextBox();

	private readonly TextBox title = new TextBox();

	private readonly TextBox review = new TextBox();

	private readonly TextBox step = new TextBox
	{
		Text = "5",
		Width = 48.0
	};

	private readonly WrapPanel tagChoices = new WrapPanel();

	private readonly WrapPanel editorTags = new WrapPanel();

	private readonly HashSet<string> editingTags = new HashSet<string>(StringComparer.Ordinal);

	private string? editingPath;

	private readonly StackPanel playbackInfo = new StackPanel
	{
		Width = 260.0,
		Margin = new Thickness(0.0, 0.0, 18.0, 0.0)
	};

	private readonly TextBlock playingTags = new TextBlock
	{
		FontSize = 12.0,
		TextWrapping = TextWrapping.Wrap,
		Margin = new Thickness(0.0, 8.0, 0.0, 16.0),
		Opacity = 0.7
	};

	private readonly TextBlock playingReview = new TextBlock
	{
		FontSize = 14.0,
		TextWrapping = TextWrapping.Wrap
	};

	private readonly HashSet<string> includedTags = new HashSet<string>(StringComparer.Ordinal);

	private readonly HashSet<string> excludedTags = new HashSet<string>(StringComparer.Ordinal);

	private readonly ScrollViewer libraryScroll = new ScrollViewer
	{
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
	};

	private readonly CheckBox favorites = new CheckBox
	{
		Content = "只看收藏",
		IsChecked = true,
		VerticalAlignment = VerticalAlignment.Center
	};

	private readonly Grid editorForm = new Grid();

	private readonly DockPanel editorNotes = new DockPanel();

	private readonly TextBlock status = new TextBlock();

	private readonly TextBlock pathLabel = new TextBlock();

	private readonly TextBlock nowPlaying = new TextBlock
	{
		Text = "选择视频或图片，开始观看",
		FontSize = 17.0
	};

	private readonly VideoHost video = new VideoHost();

	private readonly StackPanel imageTools = new StackPanel
	{
		Orientation = Orientation.Horizontal,
		Visibility = Visibility.Collapsed,
		Margin = new Thickness(8.0)
	};

	private (int X, int Y)? imageDrag;

	private double imageZoom;

	private readonly DispatcherTimer timer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(50L, 0L)
	};

	private readonly DispatcherTimer rescanTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(2L)
	};

	private readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();

	private readonly Border editor = new Border
	{
		Padding = new Thickness(16.0),
		Background = Brushes.Transparent
	};

	private readonly Button backToLibrary;

	private readonly Popup searchPopup;

	private bool playbackPage;

	private MpvPlayer? player;

	private MediaEntry? selected;

	private MediaEntry? playing;

	private bool updating;

	private bool dirty;

	private bool scanning;

	private bool indexHealthy = true;

	private volatile bool filesystemChanged;

	private readonly ConcurrentDictionary<string, byte> changedPaths = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

	private int angle;

	private DateTime lastProgressSave = DateTime.UtcNow;

	private string? currentVideoPath;

	private readonly DockPanel root;

	private readonly DockPanel header;

	private readonly Grid columns;

	private readonly Grid main;

	private readonly FrameworkElement sidebar;

	private bool fullscreen;

	private double lastPlaybackPosition;

	private bool? previousPause;

	private WindowState previousWindowState;

	private WindowStyle previousWindowStyle;

	private ResizeMode previousResizeMode;

	private Rect previousBounds;

	private readonly HashSet<Key> heldSeekKeys = new HashSet<Key>();

	private static string DataRoot => Environment.GetEnvironmentVariable("JKMASTER_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JKmaster");

	private bool viewingImage => MediaFormats.IsImage(currentVideoPath);

	public MainWindow()
	{
		base.Icon = BitmapFrame.Create(new Uri("pack://application:,,,/JKmaster;component/assets/jkmaster.ico"));
		base.Title = "JKmaster · 视频与图片收藏";
		base.Width = 1380.0;
		base.Height = 900.0;
		base.MinWidth = 1100.0;
		base.MinHeight = 720.0;
		base.Focusable = true;
		base.FontFamily = new FontFamily("Microsoft YaHei UI");
		base.FontSize = 13.0;
		base.Foreground = Brushes.White;
		base.Background = new LinearGradientBrush(Color.FromRgb(9, 8, 18), Color.FromRgb(17, 21, 32), 90.0);
		base.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse("<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">\n  <SolidColorBrush x:Key=\"{x:Static SystemColors.WindowBrushKey}\" Color=\"#111520\"/>\n  <SolidColorBrush x:Key=\"{x:Static SystemColors.WindowTextBrushKey}\" Color=\"White\"/>\n  <Style x:Key=\"PinkButton\" TargetType=\"Button\">\n    <Setter Property=\"Foreground\" Value=\"White\"/><Setter Property=\"Background\" Value=\"#fe628e\"/>\n    <Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"Button\">\n      <Border x:Name=\"Surface\" Background=\"{TemplateBinding Background}\" CornerRadius=\"6\" Padding=\"{TemplateBinding Padding}\"><ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\"/></Border>\n      <ControlTemplate.Triggers>\n        <Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"Surface\" Property=\"Opacity\" Value=\"0.85\"/></Trigger>\n        <Trigger Property=\"IsPressed\" Value=\"True\"><Setter TargetName=\"Surface\" Property=\"Opacity\" Value=\"0.65\"/></Trigger>\n        <Trigger Property=\"IsEnabled\" Value=\"False\"><Setter TargetName=\"Surface\" Property=\"Opacity\" Value=\"0.4\"/></Trigger>\n        <Trigger Property=\"IsKeyboardFocused\" Value=\"True\"><Setter TargetName=\"Surface\" Property=\"BorderBrush\" Value=\"White\"/><Setter TargetName=\"Surface\" Property=\"BorderThickness\" Value=\"1\"/></Trigger>\n      </ControlTemplate.Triggers>\n    </ControlTemplate></Setter.Value></Setter>\n  </Style>\n  <Style TargetType=\"CheckBox\"><Setter Property=\"Foreground\" Value=\"White\"/></Style>\n  <Style TargetType=\"ListBox\"><Setter Property=\"Background\" Value=\"Transparent\"/><Setter Property=\"Foreground\" Value=\"White\"/><Setter Property=\"ScrollViewer.HorizontalScrollBarVisibility\" Value=\"Disabled\"/></Style>\n  <Style TargetType=\"ListBoxItem\">\n    <Setter Property=\"HorizontalContentAlignment\" Value=\"Stretch\"/><Setter Property=\"Cursor\" Value=\"Hand\"/>\n    <Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"ListBoxItem\">\n      <Border x:Name=\"Surface\" CornerRadius=\"6\" Background=\"Transparent\" Padding=\"8\" Margin=\"0,2\"><ContentPresenter/></Border>\n      <ControlTemplate.Triggers><Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"Surface\" Property=\"Background\" Value=\"#29fe628e\"/></Trigger><Trigger Property=\"IsSelected\" Value=\"True\"><Setter TargetName=\"Surface\" Property=\"Background\" Value=\"#50fe628e\"/></Trigger></ControlTemplate.Triggers>\n    </ControlTemplate></Setter.Value></Setter>\n  </Style>\n  <Style TargetType=\"ComboBox\">\n    <Setter Property=\"Foreground\" Value=\"White\"/>\n    <Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"ComboBox\">\n      <Grid><ToggleButton Focusable=\"False\" IsChecked=\"{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}\">\n        <ToggleButton.Template><ControlTemplate TargetType=\"ToggleButton\"><Border Background=\"#111520\" BorderBrush=\"#343442\" BorderThickness=\"1\" CornerRadius=\"4\" Padding=\"8\"><TextBlock Text=\"▾\" Foreground=\"White\" HorizontalAlignment=\"Right\"/></Border></ControlTemplate></ToggleButton.Template>\n      </ToggleButton><ContentPresenter Margin=\"8,6,28,6\" IsHitTestVisible=\"False\" Content=\"{TemplateBinding SelectionBoxItem}\"/>\n      <Popup x:Name=\"PART_Popup\" IsOpen=\"{TemplateBinding IsDropDownOpen}\" Placement=\"Bottom\" AllowsTransparency=\"True\" Focusable=\"False\"><Border Background=\"#111520\" BorderBrush=\"#343442\" BorderThickness=\"1\" MinWidth=\"{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}\"><ScrollViewer MaxHeight=\"300\"><ItemsPresenter/></ScrollViewer></Border></Popup></Grid>\n    </ControlTemplate></Setter.Value></Setter>\n  </Style>\n  <Style TargetType=\"ComboBoxItem\"><Setter Property=\"Foreground\" Value=\"White\"/><Setter Property=\"Background\" Value=\"#111520\"/><Setter Property=\"Padding\" Value=\"8,6\"/></Style>\n</ResourceDictionary>"));
		Style value = new Style(typeof(Button), (Style)FindResource("PinkButton"))
		{
			Setters = 
			{
				(SetterBase)new Setter(Control.PaddingProperty, new Thickness(12.0, 7.0, 12.0, 7.0)),
				(SetterBase)new Setter(FrameworkElement.MarginProperty, new Thickness(0.0, 0.0, 8.0, 0.0)),
				(SetterBase)new Setter(FrameworkElement.CursorProperty, Cursors.Hand)
			}
		};
		base.Resources.Add(typeof(Button), value);
		Style value2 = new Style(typeof(TextBox))
		{
			Setters = 
			{
				(SetterBase)new Setter(Control.PaddingProperty, new Thickness(8.0, 6.0, 8.0, 6.0)),
				(SetterBase)new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(17, 21, 32))),
				(SetterBase)new Setter(Control.ForegroundProperty, Brushes.White),
				(SetterBase)new Setter(TextBoxBase.CaretBrushProperty, Brushes.White),
				(SetterBase)new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(52, 52, 66)))
			}
		};
		base.Resources.Add(typeof(TextBox), value2);
		root = new DockPanel
		{
			Margin = new Thickness(20.0)
		};
		base.Content = root;
		header = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
		};
		DockPanel.SetDock(header, Dock.Top);
		root.Children.Add(header);
		header.Children.Add(new TextBlock
		{
			Text = "JKmaster",
			FontSize = 27.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			Margin = new Thickness(0.0, 0.0, 24.0, 0.0)
		});
		WrapPanel wrapPanel = new WrapPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		wrapPanel.Children.Add(Button("项目", ShowProjects));
		backToLibrary = Button("← 返回标签页", ShowLibraryPage);
		backToLibrary.Visibility = Visibility.Collapsed;
		wrapPanel.Children.Add(backToLibrary);
		wrapPanel.Children.Add(Button("＋ 收藏文件", Collect));
		wrapPanel.Children.Add(Button("导入文件夹", Import));
		wrapPanel.Children.Add(Button("刷新 / 追踪", async delegate
		{
			await RefreshLibrary(scanRoots: true);
		}));
		wrapPanel.Children.Add(Button("打开文件", OpenUntracked));
		wrapPanel.Children.Add(Button("播放设置", ShowPlaybackSettings));
		header.Children.Add(wrapPanel);
		StackPanel stackPanel = new StackPanel
		{
			Width = 310.0,
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "搜索标题 / 标签 / 评价",
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		});
		stackPanel.Children.Add(search);
		favorites.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		stackPanel.Children.Add(favorites);
		searchPopup = new Popup
		{
			Child = new Border
			{
				Background = new SolidColorBrush(Color.FromRgb(17, 21, 32)),
				Padding = new Thickness(16.0),
				Child = stackPanel
			},
			StaysOpen = false,
			Placement = PlacementMode.Bottom,
			AllowsTransparency = true
		};
		Button button = Button("搜索", delegate
		{
			searchPopup.IsOpen = !searchPopup.IsOpen;
			if (searchPopup.IsOpen)
			{
				search.Focus();
			}
		});
		searchPopup.PlacementTarget = button;
		wrapPanel.Children.Add(button);
		wrapPanel.Children.Add(searchPopup);
		status.Text = "收藏数据保存在原文件旁；本机只保存位置索引。";
		status.TextWrapping = TextWrapping.Wrap;
		status.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
		DockPanel.SetDock(status, Dock.Bottom);
		root.Children.Add(status);
		columns = new Grid();
		columns.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(290.0)
		});
		columns.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(12.0)
		});
		columns.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		root.Children.Add(columns);
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(8.0, 0.0, 12.0, 0.0)
		};
		libraryScroll.Content = stackPanel2;
		sidebar = libraryScroll;
		columns.Children.Add(sidebar);
		Grid.SetColumnSpan(sidebar, 3);
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "标签筛选",
			FontSize = 20.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(8.0, 4.0, 0.0, 8.0)
		});
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "单击：包含全部所选标签\u3000·\u3000右键：排除含有该标签的文件\u3000·\u3000再次点击取消",
			Margin = new Thickness(8.0, 0.0, 0.0, 14.0)
		});
		tagChoices.Margin = new Thickness(8.0, 0.0, 0.0, 12.0);
		stackPanel2.Children.Add(tagChoices);
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "视频与图片",
			FontSize = 20.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(8.0, 14.0, 0.0, 8.0)
		});
		list.BorderThickness = new Thickness(0.0);
		list.Margin = new Thickness(0.0, 0.0, 0.0, 12.0);
		list.Template = (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"ListBox\"><ItemsPresenter/></ControlTemplate>");
		VirtualizingPanel.SetIsVirtualizing(list, value: false);
		list.ItemTemplate = (DataTemplate)XamlReader.Parse("<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">\n  <StackPanel><Grid Margin=\"4,10,4,10\">\n    <Grid.ColumnDefinitions><ColumnDefinition Width=\"220\"/><ColumnDefinition Width=\"*\"/></Grid.ColumnDefinitions>\n    <Border Height=\"124\" VerticalAlignment=\"Top\" CornerRadius=\"8\" Background=\"#202332\" ClipToBounds=\"True\">\n      <Grid><TextBlock Text=\"暂无封面\" Foreground=\"White\" Opacity=\"0.55\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\"/><Image Stretch=\"UniformToFill\"/></Grid>\n    </Border>\n    <StackPanel Grid.Column=\"1\" Margin=\"22,0,0,0\">\n      <TextBlock Text=\"{Binding Title}\" FontSize=\"19\" FontWeight=\"SemiBold\" Foreground=\"White\" TextWrapping=\"Wrap\"/>\n      <TextBlock Text=\"{Binding TagsText}\" FontSize=\"12\" Foreground=\"White\" Opacity=\"0.7\" Margin=\"0,7,0,12\" TextWrapping=\"Wrap\"/>\n      <TextBlock Text=\"{Binding Data.Review}\" FontSize=\"14\" Foreground=\"White\" TextWrapping=\"Wrap\"/>\n    </StackPanel>\n  </Grid><ContentControl Name=\"EditorSlot\"/></StackPanel></DataTemplate>");
		Style itemContainerStyle = new Style(typeof(ListBoxItem), (Style)FindResource(typeof(ListBoxItem)))
		{
			Setters = { (SetterBase)new EventSetter(FrameworkElement.LoadedEvent, (RoutedEventHandler)async delegate(object sender, RoutedEventArgs _)
			{
				if (sender is ListBoxItem { DataContext: MediaEntry dataContext } listBoxItem)
				{
					Image image = FindImage(listBoxItem);
					if (image != null)
					{
						string path = dataContext.VideoPath;
						BitmapSource source = await VideoCover.LoadAsync(dataContext);
						if (image.DataContext is MediaEntry mediaEntry && mediaEntry.VideoPath == path)
						{
							image.Source = source;
						}
						AttachEditor();
					}
				}
			}) }
		};
		list.ItemContainerStyle = itemContainerStyle;
		stackPanel2.Children.Add(list);
		main = new Grid
		{
			Visibility = Visibility.Collapsed
		};
		Grid.SetColumnSpan(main, 3);
		columns.Children.Add(main);
		main.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		DockPanel dockPanel = new DockPanel
		{
			Background = Brushes.Transparent,
			LastChildFill = true
		};
		main.Children.Add(dockPanel);
		nowPlaying.TextWrapping = TextWrapping.Wrap;
		nowPlaying.FontSize = 20.0;
		nowPlaying.FontWeight = FontWeights.SemiBold;
		playbackInfo.Children.Add(nowPlaying);
		playbackInfo.Children.Add(playingTags);
		playbackInfo.Children.Add(playingReview);
		ScrollViewer element = new ScrollViewer
		{
			Content = playbackInfo,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
		};
		DockPanel.SetDock(element, Dock.Left);
		dockPanel.Children.Add(element);
		DockPanel dockPanel2 = new DockPanel
		{
			Background = Brushes.Black
		};
		DockPanel.SetDock(imageTools, Dock.Bottom);
		dockPanel2.Children.Add(imageTools);
		imageTools.Children.Add(Button("上一张", delegate
		{
			NavigateImage(-1);
		}));
		imageTools.Children.Add(Button("下一张", delegate
		{
			NavigateImage(1);
		}));
		imageTools.Children.Add(Button("－", delegate
		{
			ZoomImage(-0.25);
		}));
		imageTools.Children.Add(Button("＋", delegate
		{
			ZoomImage(0.25);
		}));
		imageTools.Children.Add(Button("适应窗口", ResetImageView));
		imageTools.Children.Add(Button("左转", delegate
		{
			Rotate(-90);
		}));
		imageTools.Children.Add(Button("右转", delegate
		{
			Rotate(90);
		}));
		imageTools.Children.Add(Button("全屏", ToggleFullscreen));
		dockPanel2.Children.Add(new Border
		{
			Background = Brushes.Black,
			MinHeight = 130.0,
			Child = video
		});
		dockPanel.Children.Add(dockPanel2);
		editor.MinHeight = 280.0;
		Grid grid = editorForm;
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(16.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		editor.Child = grid;
		StackPanel stackPanel3 = new StackPanel();
		grid.Children.Add(stackPanel3);
		stackPanel3.Children.Add(new TextBlock
		{
			Text = "收藏资料",
			FontSize = 17.0,
			FontWeight = FontWeights.SemiBold
		});
		stackPanel3.Children.Add(new TextBlock
		{
			Text = "标题",
			Margin = new Thickness(0.0, 8.0, 0.0, 3.0)
		});
		stackPanel3.Children.Add(title);
		stackPanel3.Children.Add(new TextBlock
		{
			Text = "标签",
			Margin = new Thickness(0.0, 8.0, 0.0, 3.0)
		});
		stackPanel3.Children.Add(editorTags);
		pathLabel.TextTrimming = TextTrimming.CharacterEllipsis;
		pathLabel.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
		pathLabel.Foreground = Brushes.White;
		stackPanel3.Children.Add(pathLabel);
		DockPanel dockPanel3 = editorNotes;
		Grid.SetColumn(dockPanel3, 2);
		grid.Children.Add(dockPanel3);
		WrapPanel wrapPanel2 = new WrapPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		DockPanel.SetDock(wrapPanel2, Dock.Bottom);
		dockPanel3.Children.Add(wrapPanel2);
		wrapPanel2.Children.Add(Button("保存资料", delegate
		{
			if (SaveEditor())
			{
				ApplyFilters();
			}
		}));
		wrapPanel2.Children.Add(Button("重新关联文件", Relink));
		wrapPanel2.Children.Add(Button("所在目录", Reveal));
		wrapPanel2.Children.Add(Button("删除", DeleteSelected));
		TextBlock element2 = new TextBlock
		{
			Text = "评语",
			Margin = new Thickness(0.0, 0.0, 0.0, 5.0)
		};
		DockPanel.SetDock(element2, Dock.Top);
		dockPanel3.Children.Add(element2);
		review.AcceptsReturn = true;
		review.TextWrapping = TextWrapping.Wrap;
		review.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		dockPanel3.Children.Add(review);
		editor.IsEnabled = false;
		editor.Visibility = Visibility.Collapsed;
		search.TextChanged += delegate
		{
			ApplyFilters();
		};
		favorites.Click += delegate
		{
			ApplyFilters();
		};
		list.SelectionChanged += SelectionChanged;
		list.AddHandler(Mouse.MouseUpEvent, new MouseButtonEventHandler(EditVideo), handledEventsToo: true);
		list.AddHandler(Mouse.MouseUpEvent, new MouseButtonEventHandler(VideoClicked), handledEventsToo: true);
		list.PreviewMouseDown += delegate(object _, MouseButtonEventArgs e)
		{
			MouseButton changedButton = e.ChangedButton;
			bool flag = ((changedButton == MouseButton.Left || changedButton == MouseButton.Right) ? true : false);
			if (flag && !IsEditorSource(e.OriginalSource as DependencyObject) && ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) is ListBoxItem)
			{
				e.Handled = true;
			}
		};
		list.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return && selected != null && !IsEditorSource(e.OriginalSource as DependencyObject))
			{
				Play(selected);
				e.Handled = true;
			}
		};
		list.ItemContainerGenerator.StatusChanged += delegate
		{
			base.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(AttachEditor));
		};
		TextBox[] array = new TextBox[2] { title, review };
		for (int num = 0; num < array.Length; num++)
		{
			array[num].TextChanged += delegate
			{
				if (!updating)
				{
					dirty = true;
				}
			};
		}
		base.PreviewKeyDown += PlaybackKeyDown;
		video.PointerInput += delegate(string kind, int x, int y, double wheel)
		{
			if (player != null)
			{
				if (kind.EndsWith("-down"))
				{
					FocusPlayer();
				}
				if (viewingImage)
				{
					Safe(delegate
					{
						ImagePointer(kind, x, y, wheel);
					});
				}
				else
				{
					Safe(delegate
					{
						player.Pointer(kind, x, y, wheel);
					});
				}
			}
		};
		base.PreviewMouseWheel += delegate(object _, MouseWheelEventArgs e)
		{
			Point position = e.GetPosition(video);
			if (playbackPage && player != null && !(position.X < 0.0) && !(position.Y < 0.0) && !(position.X >= video.ActualWidth) && !(position.Y >= video.ActualHeight))
			{
				DpiScale dpi = VisualTreeHelper.GetDpi(video);
				if (viewingImage)
				{
					Safe(delegate
					{
						ZoomImage((double)e.Delta / 120.0 * 0.25);
					});
					e.Handled = true;
				}
				else
				{
					Safe(delegate
					{
						player.Pointer("wheel", (int)(position.X * dpi.DpiScaleX), (int)(position.Y * dpi.DpiScaleY), (double)e.Delta / 120.0);
					});
					e.Handled = true;
				}
			}
		};
		base.PreviewKeyUp += PlaybackKeyUp;
		base.PreviewTextInput += delegate(object _, TextCompositionEventArgs e)
		{
			if (player?.Text("user-data/uosc/menu/type") != null && !IsEditingControl())
			{
				foreach (Rune item in e.Text.EnumerateRunes())
				{
					player.Command("keypress", (item.ToString() == " ") ? "SPACE" : item.ToString());
				}
				e.Handled = true;
			}
		};
		base.Deactivated += delegate
		{
			ReleaseSeekKeys();
		};
		base.LostKeyboardFocus += delegate
		{
			ReleaseSeekKeys();
		};
		base.Loaded += async delegate
		{
			try
			{
				projects.Load();
				library = projects.Open(projects.Active.Id);
				UpdateProjectCaption();
				step.Text = library.Settings.SeekSeconds.ToString(CultureInfo.InvariantCulture);
			}
			catch (Exception ex)
			{
				indexHealthy = false;
				Tell("本地索引读取失败，为保护原文件已停止修改索引：" + ex.Message);
			}
			await RefreshLibrary(scanRoots: true);
			timer.Start();
			rescanTimer.Start();
			ResetWatchers();
		};
		timer.Tick += delegate
		{
			Tick();
		};
		rescanTimer.Tick += async delegate
		{
			if (!dirty && !scanning)
			{
				foreach (string path in changedPaths.Keys)
				{
					changedPaths.TryRemove(path, out var _);
					MediaEntry mediaEntry = entries.FirstOrDefault((MediaEntry e) => e.MetadataPath.Equals(path, StringComparison.OrdinalIgnoreCase));
					try
					{
						if (mediaEntry == null || !File.Exists(path) || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) != mediaEntry.Revision)
						{
							filesystemChanged = true;
						}
					}
					catch (IOException)
					{
						filesystemChanged = true;
					}
				}
				if (filesystemChanged)
				{
					filesystemChanged = false;
					await RefreshLibrary(scanRoots: true);
				}
			}
		};
		base.Closing += OnClosing;
	}

	private Image? FindImage(DependencyObject parent)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, i);
			if (child is Image result)
			{
				return result;
			}
			Image image = FindImage(child);
			if (image != null)
			{
				return image;
			}
		}
		return null;
	}

	private static Button Button(string text, Action action)
	{
		Button button = new Button();
		button.Content = text;
		button.Click += delegate
		{
			action();
		};
		return button;
	}

	private void Tell(string message)
	{
		status.Text = message;
	}

	private void Safe(Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			Tell(ex.Message);
			MessageBox.Show(this, ex.Message, "JKmaster", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
	}

	private void TryCreatePlayer()
	{
		if (player != null)
		{
			return;
		}
		try
		{
			player = new MpvPlayer(video.WindowHandle);
			player.Set("volume", library.Settings.Volume.ToString(CultureInfo.InvariantCulture));
			player.FileLoaded += delegate
			{
				string path = player.Text("path");
				if (path != null && !string.Equals(currentVideoPath, path, StringComparison.OrdinalIgnoreCase))
				{
					if (!SaveEditor())
					{
						return;
					}
					currentVideoPath = path;
					playing = entries.FirstOrDefault((MediaEntry e) => e.VideoPath.Equals(path, StringComparison.OrdinalIgnoreCase));
					UpdatePlaybackInfo();
				}
				angle = playing?.Data.Playback.RotationDegrees ?? 0;
				ConfigureMediaView();
				player.Set("video-rotate", angle.ToString());
				double num = (lastPlaybackPosition = playing?.Data.Playback.PositionSeconds ?? 0.0);
				double? num2 = player.Number("duration");
				if (!viewingImage && num > 0.0 && (!num2.HasValue || num < num2 - 1.0))
				{
					player.Seek(num, absolute: true);
				}
			};
			player.FileEnding += delegate
			{
				SaveProgress();
			};
			player.Error += delegate(string message)
			{
				string message2;
				if (!viewingImage)
				{
					message2 = message;
				}
				else
				{
					string? extension = Path.GetExtension(currentVideoPath);
					message2 = "图片预览失败：" + message + ((extension != null && extension.Equals(".psd", StringComparison.OrdinalIgnoreCase)) ? "。PSD 需要包含可读取的合成图像，可尝试在 Photoshop 中启用最大兼容性后保存。" : "");
				}
				Tell(message2);
			};
			player.InputAction += HandlePlaybackAction;
			player.UoscReady += ConfigureMediaView;
		}
		catch (Exception ex) when (((ex is DllNotFoundException || ex is BadImageFormatException || ex is EntryPointNotFoundException) ? 1 : 0) != 0)
		{
			player?.Dispose();
			player = null;
			Tell("播放组件未就绪：请重新构建（构建会自动准备依赖）。收藏功能可正常使用。");
		}
		catch (Exception ex2)
		{
			player?.Dispose();
			player = null;
			Tell("播放组件初始化失败：" + ex2.Message);
		}
	}

	private void WithPlayer(Action<MpvPlayer> action)
	{
		Safe(delegate
		{
			TryCreatePlayer();
			if (player == null)
			{
				throw new InvalidOperationException("缺少可用的 x64 libmpv-2.dll，请重新构建（构建会自动准备依赖）。");
			}
			if (player.Loaded)
			{
				action(player);
			}
		});
	}

	private void Tick()
	{
		try
		{
			player?.Poll();
			MpvPlayer? mpvPlayer = player;
			if (mpvPlayer == null || !mpvPlayer.Loaded)
			{
				return;
			}
			lastPlaybackPosition = player.Number("time-pos") ?? lastPlaybackPosition;
			library.Settings.Volume = player.Number("volume") ?? library.Settings.Volume;
			if (viewingImage)
			{
				return;
			}
			bool? flag = player.Flag("pause");
			if (flag != previousPause)
			{
				previousPause = flag;
				if (!scanning)
				{
					SaveProgress();
				}
			}
			if (!scanning && (DateTime.UtcNow - lastProgressSave).TotalSeconds >= 15.0)
			{
				SaveProgress();
			}
		}
		catch (Exception ex)
		{
			Tell("播放状态：" + ex.Message);
		}
	}

	private double ReadStep()
	{
		if (!double.TryParse(step.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !double.IsFinite(result) || result <= 0.0 || result > 3600.0)
		{
			step.Text = library.Settings.SeekSeconds.ToString(CultureInfo.InvariantCulture);
			Tell("跳转时间请输入 0～3600 之间的正数。");
			return library.Settings.SeekSeconds;
		}
		library.Settings.SeekSeconds = result;
		return result;
	}

	private void Seek(int direction)
	{
		if (viewingImage)
		{
			NavigateImage(direction);
			return;
		}
		WithPlayer(delegate(MpvPlayer p)
		{
			p.Seek((double)direction * ReadStep());
			p.Command("script-message-to", "uosc", "flash-elements", "timeline");
		});
	}

	private void TogglePause()
	{
		if (!viewingImage)
		{
			WithPlayer(delegate(MpvPlayer p)
			{
				p.Command("cycle", "pause");
				SaveProgress();
			});
		}
	}

	private void HandlePlaybackAction(string action)
	{
		if (action == null)
		{
			return;
		}
		switch (action.Length)
		{
		case 4:
			switch (action[0])
			{
			case 'b':
				if (action == "back")
				{
					Seek(-1);
				}
				break;
			case 'm':
				if (action == "menu")
				{
					ShowPlayerMenu();
				}
				break;
			case 'o':
				if (action == "open")
				{
					base.Dispatcher.BeginInvoke((Action)delegate
					{
						OpenUntracked();
					});
				}
				break;
			}
			break;
		case 7:
			switch (action[0])
			{
			case 'f':
				if (action == "forward")
				{
					Seek(1);
				}
				break;
			case 'z':
				if (action == "zoom-in")
				{
					ZoomImage(0.25);
				}
				break;
			}
			break;
		case 10:
			switch (action[0])
			{
			case 'f':
				if (action == "fullscreen")
				{
					ToggleFullscreen();
				}
				break;
			case 'r':
				if (action == "reset-view" && viewingImage)
				{
					ResetImageView();
				}
				break;
			}
			break;
		case 8:
			switch (action[0])
			{
			case 's':
				if (action == "settings")
				{
					base.Dispatcher.BeginInvoke((Action)delegate
					{
						ShowPlaybackSettings();
					});
				}
				break;
			case 'z':
				if (action == "zoom-out")
				{
					ZoomImage(-0.25);
				}
				break;
			}
			break;
		case 12:
			switch (action[8])
			{
			case 'i':
				if (action == "rotate-right")
				{
					Rotate(90);
				}
				break;
			case 'e':
				if (action == "rotate-reset")
				{
					Rotate(-angle);
				}
				break;
			}
			break;
		case 5:
			if (action == "pause")
			{
				TogglePause();
			}
			break;
		case 15:
			if (action == "exit-fullscreen" && fullscreen)
			{
				ToggleFullscreen();
			}
			break;
		case 11:
			if (action == "rotate-left")
			{
				Rotate(-90);
			}
			break;
		case 6:
		case 9:
		case 13:
		case 14:
			break;
		}
	}

	private void ShowPlayerMenu()
	{
		if (player == null)
		{
			return;
		}
		if (viewingImage)
		{
			ToggleFullscreen();
			return;
		}
		FocusPlayer();
		if (player.Text("user-data/uosc/menu/type") == "jkmaster-menu")
		{
			player.Command("script-message-to", "uosc", "close-menu", "jkmaster-menu");
			return;
		}
		var value = new
		{
			type = "jkmaster-menu",
			title = "播放菜单",
			items = new object[9]
			{
				Item("打开视频或图片…", new string[2] { "script-message", "jkmaster-open" }),
				Item("播放 / 暂停", new string[2] { "cycle", "pause" }),
				Item("字幕", new string[2] { "script-binding", "uosc/subtitles" }),
				Item("音轨", new string[2] { "script-binding", "uosc/audio" }),
				Item("章节", new string[2] { "script-binding", "uosc/chapters" }),
				Item("播放列表 / 当前目录", new string[2] { "script-binding", "uosc/items" }),
				new
				{
					title = "旋转画面",
					items = new object[3]
					{
						Item("左转 90°", new string[2] { "script-message", "jkmaster-rotate-left" }),
						Item("右转 90°", new string[2] { "script-message", "jkmaster-rotate-right" }),
						Item("恢复方向", new string[2] { "script-message", "jkmaster-rotate-reset" })
					}
				},
				Item($"跳转设置…（当前 {ReadStep()} 秒）", new string[2] { "script-message", "jkmaster-settings" }),
				Item(fullscreen ? "退出全屏" : "全屏", new string[2] { "script-message", "jkmaster-fullscreen" })
			}
		};
		player.Command("script-message-to", "uosc", "open-menu", JsonSerializer.Serialize(value));
		static object Item(string title, string[] command)
		{
			return new
			{
				title = title,
				value = command
			};
		}
	}

	private void ShowPlaybackSettings()
	{
		Window dialog = new Window
		{
			Background = base.Background,
			Foreground = Brushes.White,
			Resources = base.Resources,
			Title = "播放设置",
			Owner = this,
			Width = 370.0,
			Height = 225.0,
			ResizeMode = ResizeMode.NoResize,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			FontFamily = base.FontFamily,
			FontSize = base.FontSize
		};
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(22.0)
		};
		dialog.Content = stackPanel;
		stackPanel.Children.Add(new TextBlock
		{
			Text = "每次快进 / 后退的秒数（支持小数）"
		});
		TextBox value = new TextBox
		{
			Text = ReadStep().ToString(CultureInfo.InvariantCulture),
			Margin = new Thickness(0.0, 10.0, 0.0, 16.0),
			Padding = new Thickness(8.0)
		};
		stackPanel.Children.Add(value);
		Button button = Button("保存", delegate
		{
			if (!double.TryParse(value.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !double.IsFinite(result) || result <= 0.0 || result > 3600.0)
			{
				MessageBox.Show(dialog, "请输入大于 0、不超过 3600 的秒数。");
			}
			else
			{
				Safe(delegate
				{
					step.Text = value.Text;
					ReadStep();
					library.SaveSettings();
					dialog.DialogResult = true;
				});
			}
		});
		button.IsDefault = true;
		stackPanel.Children.Add(button);
		dialog.ShowDialog();
	}

	private bool IsEditingControl()
	{
		for (DependencyObject dependencyObject = Keyboard.FocusedElement as DependencyObject; dependencyObject != null; dependencyObject = ((dependencyObject is Visual) ? VisualTreeHelper.GetParent(dependencyObject) : LogicalTreeHelper.GetParent(dependencyObject)))
		{
			if ((dependencyObject is TextBoxBase || dependencyObject is PasswordBox || dependencyObject is ComboBox || dependencyObject is Slider) ? true : false)
			{
				return true;
			}
		}
		return false;
	}

	private void PlaybackKeyDown(object sender, KeyEventArgs e)
	{
		if (!IsEditingControl() && player?.Text("user-data/uosc/menu/type") != null)
		{
			string text = e.Key switch
			{
				Key.Escape => "ESC", 
				Key.Return => "ENTER", 
				Key.Back => "BS", 
				Key.Delete => "DEL", 
				Key.Left => "LEFT", 
				Key.Right => "RIGHT", 
				Key.Up => "UP", 
				Key.Down => "DOWN", 
				Key.Home => "HOME", 
				Key.End => "END", 
				Key.Prior => "PGUP", 
				Key.Next => "PGDWN", 
				Key.Space => "SPACE", 
				_ => null, 
			};
			if (text != null)
			{
				player.Command("keypress", text);
				e.Handled = true;
				return;
			}
		}
		if (e.Key == Key.F11 || (e.Key == Key.Escape && fullscreen))
		{
			if (!e.IsRepeat)
			{
				ToggleFullscreen();
			}
			e.Handled = true;
		}
		else
		{
			if (!playbackPage || Keyboard.Modifiers != ModifierKeys.None || IsEditingControl())
			{
				return;
			}
			MpvPlayer? mpvPlayer = player;
			if (mpvPlayer == null || !mpvPlayer.Loaded)
			{
				return;
			}
			Key key;
			if (viewingImage)
			{
				key = e.Key;
				if ((key == Key.Left || key == Key.Right) ? true : false)
				{
					if (!e.IsRepeat)
					{
						NavigateImage((e.Key != Key.Left) ? 1 : (-1));
					}
					e.Handled = true;
					return;
				}
				bool flag;
				switch (e.Key)
				{
				case Key.Add:
				case Key.Subtract:
				case Key.OemPlus:
				case Key.OemMinus:
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (flag)
				{
					key = e.Key;
					flag = ((key == Key.Add || key == Key.OemPlus) ? true : false);
					ZoomImage(flag ? 0.25 : (-0.25));
					e.Handled = true;
				}
				else if (e.Key == Key.Home)
				{
					ResetImageView();
					e.Handled = true;
				}
				return;
			}
			key = e.Key;
			if ((key == Key.Left || key == Key.Right) ? true : false)
			{
				if (heldSeekKeys.Add(e.Key))
				{
					Safe(delegate
					{
						player.Command("keydown", (e.Key == Key.Left) ? "LEFT" : "RIGHT");
					});
				}
				e.Handled = true;
			}
			else if (e.Key == Key.Space)
			{
				if (!e.IsRepeat)
				{
					TogglePause();
				}
				e.Handled = true;
			}
		}
	}

	private void PlaybackKeyUp(object sender, KeyEventArgs e)
	{
		if (heldSeekKeys.Remove(e.Key))
		{
			Safe(delegate
			{
				player?.Command("keyup", (e.Key == Key.Left) ? "LEFT" : "RIGHT");
			});
			e.Handled = true;
		}
	}

	private void ReleaseSeekKeys()
	{
		heldSeekKeys.Clear();
		if (player != null)
		{
			Safe(delegate
			{
				player.Command("keyup", "");
			});
		}
	}

	private void ToggleFullscreen()
	{
		if (playbackPage)
		{
			ReleaseSeekKeys();
			if (!fullscreen)
			{
				previousWindowState = base.WindowState;
				previousWindowStyle = base.WindowStyle;
				previousResizeMode = base.ResizeMode;
				previousBounds = ((base.WindowState == WindowState.Normal) ? new Rect(base.Left, base.Top, base.ActualWidth, base.ActualHeight) : base.RestoreBounds);
				fullscreen = true;
				DockPanel dockPanel = header;
				TextBlock textBlock = status;
				Visibility visibility = (playbackInfo.Visibility = Visibility.Collapsed);
				Visibility visibility3 = (textBlock.Visibility = visibility);
				dockPanel.Visibility = visibility3;
				ColumnDefinition columnDefinition = columns.ColumnDefinitions[0];
				GridLength width = (columns.ColumnDefinitions[1].Width = new GridLength(0.0));
				columnDefinition.Width = width;
				root.Margin = new Thickness(0.0);
				base.WindowState = WindowState.Normal;
				base.WindowStyle = WindowStyle.None;
				base.ResizeMode = ResizeMode.NoResize;
				base.WindowState = WindowState.Maximized;
			}
			else
			{
				fullscreen = false;
				base.WindowState = WindowState.Normal;
				base.WindowStyle = previousWindowStyle;
				base.ResizeMode = previousResizeMode;
				base.Left = previousBounds.Left;
				base.Top = previousBounds.Top;
				base.Width = previousBounds.Width;
				base.Height = previousBounds.Height;
				base.WindowState = previousWindowState;
				DockPanel dockPanel2 = header;
				TextBlock textBlock2 = status;
				Visibility visibility = (playbackInfo.Visibility = Visibility.Visible);
				Visibility visibility3 = (textBlock2.Visibility = visibility);
				dockPanel2.Visibility = visibility3;
				columns.ColumnDefinitions[0].Width = new GridLength(290.0);
				columns.ColumnDefinitions[1].Width = new GridLength(12.0);
				root.Margin = new Thickness(20.0);
			}
			FocusPlayer();
		}
	}

	private void VideoClicked(object sender, MouseButtonEventArgs e)
	{
		if (e.ChangedButton == MouseButton.Left && !playbackPage)
		{
			ListBoxItem listBoxItem = ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) as ListBoxItem;
			if (!e.Handled && !IsEditorSource(e.OriginalSource as DependencyObject) && listBoxItem?.Content is MediaEntry mediaEntry && SaveEditor())
			{
				list.SelectedItem = mediaEntry;
				Play(mediaEntry);
				e.Handled = true;
			}
		}
	}

	private bool IsEditorSource(DependencyObject? source)
	{
		while (source != null)
		{
			if (source == editor)
			{
				return true;
			}
			source = ((source is Visual) ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source));
		}
		return false;
	}

	private void DetachEditor()
	{
		if (editor.Parent is ContentControl contentControl)
		{
			contentControl.Content = null;
		}
		else if (editor.Parent is Panel panel)
		{
			panel.Children.Remove(editor);
		}
	}

	private void AttachEditor()
	{
		editor.Visibility = Visibility.Collapsed;
		if (playbackPage)
		{
			if (selected != null && selected == playing)
			{
				if (editor.Parent != playbackInfo)
				{
					DetachEditor();
					playbackInfo.Children.Add(editor);
				}
				editorForm.ColumnDefinitions[0].Width = new GridLength(1.0, GridUnitType.Star);
				ColumnDefinition columnDefinition = editorForm.ColumnDefinitions[1];
				GridLength width = (editorForm.ColumnDefinitions[2].Width = new GridLength(0.0));
				columnDefinition.Width = width;
				Grid.SetColumn(editorNotes, 0);
				Grid.SetRow(editorNotes, 1);
				editorNotes.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
				review.MinHeight = 140.0;
				editor.Padding = new Thickness(0.0, 16.0, 0.0, 0.0);
				editor.Visibility = Visibility.Visible;
			}
			return;
		}
		editorForm.ColumnDefinitions[1].Width = new GridLength(16.0);
		editorForm.ColumnDefinitions[2].Width = new GridLength(1.0, GridUnitType.Star);
		Grid.SetColumn(editorNotes, 2);
		Grid.SetRow(editorNotes, 0);
		editorNotes.Margin = new Thickness(0.0);
		review.MinHeight = 0.0;
		editor.Padding = new Thickness(16.0);
		if (selected == null || selected.MetadataPath != editingPath || !(list.ItemContainerGenerator.ContainerFromItem(selected) is ListBoxItem listBoxItem))
		{
			return;
		}
		listBoxItem.ApplyTemplate();
		ContentControl contentControl = FindDescendant<ContentControl>(listBoxItem);
		if (!(contentControl?.Name != "EditorSlot"))
		{
			if (editor.Parent != contentControl)
			{
				DetachEditor();
				contentControl.Content = editor;
			}
			editor.Visibility = Visibility.Visible;
		}
	}

	private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, i);
			if (child is T result)
			{
				return result;
			}
			T val = FindDescendant<T>(child);
			if (val != null)
			{
				return val;
			}
		}
		return null;
	}

	private void EditVideo(object sender, MouseButtonEventArgs e)
	{
		if (e.ChangedButton == MouseButton.Right && !playbackPage && !IsEditorSource(e.OriginalSource as DependencyObject) && (ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) as ListBoxItem)?.Content is MediaEntry mediaEntry && SaveEditor())
		{
			list.SelectedItem = mediaEntry;
			if (selected == mediaEntry)
			{
				editingPath = mediaEntry.MetadataPath;
				UpdateLayout();
				AttachEditor();
				e.Handled = true;
			}
		}
	}

	private void UpdatePlaybackInfo()
	{
		nowPlaying.Text = playing?.Title ?? ((currentVideoPath == null) ? "选择视频或图片，开始观看" : Path.GetFileNameWithoutExtension(currentVideoPath));
		playingTags.Text = playing?.TagsText ?? "";
		playingReview.Text = playing?.Data.Review ?? "";
		if (playbackPage && (selected != playing || !dirty))
		{
			LoadEditor(playing);
		}
	}

	private void RefreshEditorTags()
	{
		editorTags.Children.Clear();
		foreach (string tag in library.Tags.Concat(editingTags).Distinct<string>(StringComparer.Ordinal))
		{
			Button button = Button((editingTags.Contains(tag) ? "✓ " : "") + tag, delegate
			{
				if (!editingTags.Add(tag))
				{
					editingTags.Remove(tag);
				}
				dirty = true;
				RefreshEditorTags();
			});
			button.Margin = new Thickness(0.0, 0.0, 6.0, 6.0);
			if (editingTags.Contains(tag))
			{
				button.Background = new SolidColorBrush(Color.FromRgb(185, 53, 96));
			}
			editorTags.Children.Add(button);
		}
		editorTags.Children.Add(Button("+", delegate
		{
			ShowAddTag(assign: true);
		}));
		editorTags.Children.Add(Button("−", ShowDeleteTags));
	}

	private Window TagDialog(string caption, double height)
	{
		return new Window
		{
			Title = caption,
			Owner = this,
			Width = 480.0,
			Height = height,
			MinWidth = 380.0,
			MinHeight = 160.0,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Background = base.Background,
			Foreground = base.Foreground,
			FontFamily = base.FontFamily,
			FontSize = base.FontSize,
			Resources = base.Resources
		};
	}

	private void UpdateProjectCaption()
	{
		base.Title = "JKmaster · " + projects.Active.Name;
	}

	private void ShowProjects()
	{
		if (scanning || !indexHealthy)
		{
			Tell("请等待读取完成，或先修复本地数据。");
			return;
		}
		Window dialog = TagDialog("项目", 480.0);
		dialog.Width = 560.0;
		DockPanel panel = new DockPanel
		{
			Margin = new Thickness(20.0)
		};
		dialog.Content = panel;
		TextBlock heading = new TextBlock
		{
			Text = "当前项目：" + projects.Active.Name,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		DockPanel.SetDock(heading, Dock.Top);
		panel.Children.Add(heading);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0)
		};
		DockPanel.SetDock(stackPanel, Dock.Bottom);
		panel.Children.Add(stackPanel);
		stackPanel.Children.Add(new TextBlock
		{
			Text = "新增项目名称",
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		});
		TextBox input = new TextBox
		{
			MaxLength = 80
		};
		stackPanel.Children.Add(input);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(wrapPanel);
		ListBox choices = new ListBox
		{
			DisplayMemberPath = "Name"
		};
		panel.Children.Add(choices);
		wrapPanel.Children.Add(Button("切换项目", async delegate
		{
			await Run(async delegate
			{
				ProjectInfo projectInfo = choices.SelectedItem as ProjectInfo;
				bool flag = projectInfo != null;
				if (flag)
				{
					flag = await SwitchProject(projectInfo.Id);
				}
				if (flag)
				{
					panel.IsEnabled = true;
					dialog.Close();
				}
			});
		}));
		wrapPanel.Children.Add(Button("新增项目", async delegate
		{
			await Run(async delegate
			{
				ProjectInfo projectInfo = projects.Create(input.Text);
				input.Clear();
				if (await SwitchProject(projectInfo.Id))
				{
					panel.IsEnabled = true;
					dialog.Close();
				}
			});
		}));
		wrapPanel.Children.Add(Button("删除项目", async delegate
		{
			await Run(async delegate
			{
				object selectedItem = choices.SelectedItem;
				ProjectInfo target = selectedItem as ProjectInfo;
				if (target != null)
				{
					if (projects.Projects.Count == 1)
					{
						throw new InvalidDataException("至少需要保留一个项目。");
					}
					if (MessageBox.Show(dialog, "确认删除项目“" + target.Name + "”？\n\n将删除此项目的本地收藏索引、标签队列及设置。媒体原文件和旁边的资料 JSON 会保留，可以重新导入。", "删除项目", MessageBoxButton.OKCancel, MessageBoxImage.Exclamation) == MessageBoxResult.OK)
					{
						bool flag = target.Id == projects.Active.Id;
						if (flag)
						{
							flag = !(await SwitchProject(projects.Projects.First((ProjectInfo p) => p.Id != target.Id).Id));
						}
						if (!flag)
						{
							projects.Delete(target.Id);
							Tell("项目已删除，原文件和资料 JSON 已保留。");
						}
					}
				}
			});
		}));
		Button button = Button("关闭", dialog.Close);
		button.IsCancel = true;
		wrapPanel.Children.Add(button);
		dialog.Closing += delegate(object? _, CancelEventArgs e)
		{
			if (!panel.IsEnabled)
			{
				e.Cancel = true;
			}
		};
		Reload();
		dialog.ShowDialog();
		void Reload()
		{
			choices.ItemsSource = projects.Projects.ToList();
			choices.SelectedItem = projects.Active;
			heading.Text = "当前项目：" + projects.Active.Name;
		}
		async Task Run(Func<Task> action)
		{
			panel.IsEnabled = false;
			try
			{
				await action();
			}
			catch (Exception ex)
			{
				MessageBox.Show(dialog, ex.Message, "项目", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
			finally
			{
				panel.IsEnabled = true;
				Reload();
			}
		}
	}

	private async Task<bool> SwitchProject(Guid id)
	{
		if (scanning || !indexHealthy)
		{
			return false;
		}
		if (id == projects.Active.Id)
		{
			return true;
		}
		if (!SaveEditor() || !SaveProgress())
		{
			return false;
		}
		Library library = projects.Open(id);
		ReadStep();
		this.library.SaveSettings();
		projects.Activate(id);
		timer.Stop();
		rescanTimer.Stop();
		try
		{
			foreach (FileSystemWatcher watcher in watchers)
			{
				watcher.Dispose();
			}
			watchers.Clear();
			if (fullscreen)
			{
				ToggleFullscreen();
			}
			ReleaseSeekKeys();
			playing = null;
			currentVideoPath = null;
			player?.Dispose();
			player = null;
			previousPause = null;
			lastPlaybackPosition = 0.0;
			angle = 0;
			imageZoom = 0.0;
			imageDrag = null;
			imageTools.Visibility = Visibility.Collapsed;
			playbackPage = false;
			main.Visibility = Visibility.Collapsed;
			sidebar.Visibility = Visibility.Visible;
			backToLibrary.Visibility = Visibility.Collapsed;
			searchPopup.IsOpen = false;
			updating = true;
			dirty = false;
			editingPath = null;
			selected = null;
			entries.Clear();
			list.ItemsSource = null;
			includedTags.Clear();
			excludedTags.Clear();
			editingTags.Clear();
			search.Clear();
			favorites.IsChecked = true;
			updating = false;
			this.library = library;
			changedPaths.Clear();
			filesystemChanged = false;
			step.Text = this.library.Settings.SeekSeconds.ToString(CultureInfo.InvariantCulture);
			UpdateProjectCaption();
			DetachEditor();
			LoadEditor(null);
			UpdatePlaybackInfo();
			await RefreshLibrary(scanRoots: true);
			libraryScroll.ScrollToTop();
			list.Focus();
			ResetWatchers();
			return true;
		}
		finally
		{
			timer.Start();
			rescanTimer.Start();
		}
	}

	private void ShowAddTag(bool assign)
	{
		Window dialog = TagDialog("新增标签", 180.0);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(20.0)
		};
		dialog.Content = dockPanel;
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0)
		};
		DockPanel.SetDock(stackPanel, Dock.Bottom);
		dockPanel.Children.Add(stackPanel);
		TextBox input = new TextBox
		{
			VerticalAlignment = VerticalAlignment.Top
		};
		dockPanel.Children.Add(input);
		Button button = Button("确认", delegate
		{
			Safe(delegate
			{
				library.AddTag(input.Text);
				if (assign && selected != null)
				{
					editingTags.Add(input.Text.Trim());
					dirty = true;
				}
				RefreshTagChoices();
				RefreshEditorTags();
				dialog.Close();
			});
		});
		button.IsDefault = true;
		stackPanel.Children.Add(button);
		Button button2 = Button("取消", dialog.Close);
		button2.IsCancel = true;
		stackPanel.Children.Add(button2);
		dialog.Loaded += delegate
		{
			input.Focus();
		};
		dialog.ShowDialog();
	}

	private void ShowDeleteTags()
	{
		if (!SaveEditor())
		{
			return;
		}
		Window dialog = TagDialog("删除标签", 360.0);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(20.0)
		};
		dialog.Content = dockPanel;
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0)
		};
		DockPanel.SetDock(stackPanel, Dock.Bottom);
		dockPanel.Children.Add(stackPanel);
		WrapPanel wrapPanel = new WrapPanel();
		dockPanel.Children.Add(new ScrollViewer
		{
			Content = wrapPanel,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		});
		HashSet<string> removed = new HashSet<string>(StringComparer.Ordinal);
		foreach (string tag in library.Tags.Concat(entries.SelectMany((MediaEntry e) => e.Data.Tags)).Distinct<string>(StringComparer.Ordinal))
		{
			Button chip = new Button
			{
				Content = tag,
				Margin = new Thickness(0.0, 0.0, 8.0, 8.0)
			};
			chip.Click += delegate
			{
				if (!removed.Add(tag))
				{
					removed.Remove(tag);
				}
				chip.Content = (removed.Contains(tag) ? "✓ " : "") + tag;
				chip.Background = new SolidColorBrush(removed.Contains(tag) ? Color.FromRgb(185, 53, 96) : Color.FromRgb(254, 98, 142));
			};
			wrapPanel.Children.Add(chip);
		}
		Button button = Button("确认", delegate
		{
			Safe(delegate
			{
				if (SaveProgress())
				{
					library.DeleteTags(removed);
					foreach (MediaEntry entry in entries)
					{
						MediaEntry mediaEntry = Library.Read(entry.MetadataPath);
						entry.Data = mediaEntry.Data;
						entry.Revision = mediaEntry.Revision;
					}
					editingTags.ExceptWith(removed);
					RefreshTagChoices();
					UpdatePlaybackInfo();
					ApplyFilters();
					dialog.Close();
				}
			});
		});
		button.IsDefault = true;
		stackPanel.Children.Add(button);
		Button button2 = Button("取消", dialog.Close);
		button2.IsCancel = true;
		stackPanel.Children.Add(button2);
		dialog.ShowDialog();
	}

	private void ShowPlaybackPage()
	{
		playbackPage = true;
		FrameworkElement frameworkElement = sidebar;
		Visibility visibility = (editor.Visibility = Visibility.Collapsed);
		frameworkElement.Visibility = visibility;
		main.Visibility = Visibility.Visible;
		backToLibrary.Visibility = Visibility.Visible;
		UpdatePlaybackInfo();
		UpdateLayout();
	}

	private void ShowLibraryPage()
	{
		if (!SaveEditor())
		{
			return;
		}
		if (fullscreen)
		{
			ToggleFullscreen();
		}
		ReleaseSeekKeys();
		Safe(delegate
		{
			MpvPlayer? mpvPlayer = player;
			if (mpvPlayer != null && mpvPlayer.Loaded)
			{
				player.Command("script-message-to", "uosc", "close-menu");
				player.Set("pause", "yes");
				SaveProgress();
			}
		});
		playbackPage = false;
		main.Visibility = Visibility.Collapsed;
		sidebar.Visibility = Visibility.Visible;
		LoadEditor(list.SelectedItem as MediaEntry);
		backToLibrary.Visibility = Visibility.Collapsed;
		list.Focus();
	}

	private void FocusPlayer()
	{
		FocusManager.SetFocusedElement(this, this);
		Keyboard.Focus(this);
	}

	private void ConfigureMediaView()
	{
		if (player != null)
		{
			imageTools.Visibility = ((!viewingImage) ? Visibility.Collapsed : Visibility.Visible);
			imageDrag = null;
			player.Command("script-message-to", "uosc", "close-menu");
			player.Command("script-message-to", "uosc", "disable-elements", "jkmaster-images", viewingImage ? "timeline,controls,volume,top_bar,speed" : "");
			player.Set("loop-file", viewingImage ? "inf" : "no");
			player.Set("pause", "no");
			ResetImageView();
		}
	}

	private void ResetImageView()
	{
		imageZoom = 0.0;
		if (player != null)
		{
			player.Set("video-zoom", "0");
			player.Set("video-pan-x", "0");
			player.Set("video-pan-y", "0");
		}
	}

	private void ZoomImage(double delta)
	{
		if (viewingImage)
		{
			MpvPlayer? mpvPlayer = player;
			if (mpvPlayer != null && mpvPlayer.Loaded)
			{
				imageZoom = Math.Clamp(imageZoom + delta, -2.0, 5.0);
				player.Set("video-zoom", imageZoom.ToString(CultureInfo.InvariantCulture));
			}
		}
	}

	private void ImagePointer(string kind, int x, int y, double wheel)
	{
		MpvPlayer? mpvPlayer = player;
		if (mpvPlayer == null || !mpvPlayer.Loaded)
		{
			return;
		}
		bool flag;
		switch (kind)
		{
		case "wheel":
			ZoomImage(wheel * 0.25);
			return;
		case "left-double":
			imageDrag = null;
			ToggleFullscreen();
			return;
		case "right-up":
			ToggleFullscreen();
			return;
		case "left-down":
			imageDrag = (x, y);
			return;
		case "left-up":
		case "cancel":
		case "leave":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			imageDrag = null;
		}
		else if (kind == "move")
		{
			(int, int)? tuple = imageDrag;
			if (tuple.HasValue)
			{
				(int, int) valueOrDefault = tuple.GetValueOrDefault();
				DpiScale dpi = VisualTreeHelper.GetDpi(video);
				double num = Math.Max(1.0, (player.Number("dwidth") ?? video.ActualWidth) * Math.Pow(2.0, imageZoom));
				double num2 = Math.Max(1.0, (player.Number("dheight") ?? video.ActualHeight) * Math.Pow(2.0, imageZoom));
				double num3 = Math.Min(video.ActualWidth * dpi.DpiScaleX / Math.Max(1.0, player.Number("dwidth") ?? num), video.ActualHeight * dpi.DpiScaleY / Math.Max(1.0, player.Number("dheight") ?? num2));
				player.Set("video-pan-x", (player.Number("video-pan-x").GetValueOrDefault() + (double)(x - valueOrDefault.Item1) / Math.Max(1.0, num * num3)).ToString(CultureInfo.InvariantCulture));
				player.Set("video-pan-y", (player.Number("video-pan-y").GetValueOrDefault() + (double)(y - valueOrDefault.Item2) / Math.Max(1.0, num2 * num3)).ToString(CultureInfo.InvariantCulture));
				imageDrag = (x, y);
			}
		}
	}

	private void NavigateImage(int direction)
	{
		Safe(delegate
		{
			if (viewingImage && currentVideoPath != null && SaveEditor())
			{
				List<string> list = ((playing != null) ? (from MediaEntry e in this.list.Items
					where e.Online && MediaFormats.IsImage(e.VideoPath)
					select e.VideoPath).ToList() : Directory.EnumerateFiles(Path.GetDirectoryName(currentVideoPath)).Where(MediaFormats.IsImage).OrderBy<string, string>((string p) => p, StringComparer.OrdinalIgnoreCase)
					.ToList());
				int num = list.FindIndex((string p) => p.Equals(currentVideoPath, StringComparison.OrdinalIgnoreCase));
				if (num < 0 || num + direction < 0 || num + direction >= list.Count)
				{
					Tell((direction < 0) ? "已经是第一张图片。" : "已经是最后一张图片。");
				}
				else
				{
					SaveProgress();
					currentVideoPath = list[num + direction];
					playing = entries.FirstOrDefault((MediaEntry e) => e.VideoPath.Equals(currentVideoPath, StringComparison.OrdinalIgnoreCase));
					UpdatePlaybackInfo();
					player?.Open(currentVideoPath);
					FocusPlayer();
					Tell("正在查看：" + currentVideoPath);
				}
			}
		});
	}

	private void Rotate(int delta)
	{
		WithPlayer(delegate(MpvPlayer p)
		{
			angle = ((angle + delta) % 360 + 360) % 360;
			p.Set("video-rotate", angle.ToString());
			p.Command("show-text", $"旋转 {angle}°");
			SaveProgress();
		});
	}

	private bool SaveProgress()
	{
		lastProgressSave = DateTime.UtcNow;
		if (playing != null)
		{
			MpvPlayer? mpvPlayer = player;
			if (mpvPlayer != null && mpvPlayer.Loaded && (!dirty || playing != selected))
			{
				try
				{
					if (!viewingImage)
					{
						playing.Data.Playback.PositionSeconds = player.Number("time-pos") ?? lastPlaybackPosition;
					}
					playing.Data.Playback.RotationDegrees = angle;
					Library.Save(playing);
					return true;
				}
				catch (Exception ex)
				{
					Tell("播放进度未保存：" + ex.Message);
					return false;
				}
			}
		}
		return true;
	}

	private void Play(MediaEntry entry)
	{
		Safe(delegate
		{
			if (!entry.Online)
			{
				throw new FileNotFoundException("文件离线。请导入新目录，或点击“重新关联文件”。");
			}
			if (SaveEditor())
			{
				SaveProgress();
				ShowPlaybackPage();
				TryCreatePlayer();
				if (player == null)
				{
					throw new InvalidOperationException("播放组件未就绪，请重新构建（构建会自动准备依赖）。");
				}
				playing = entry;
				currentVideoPath = entry.VideoPath;
				UpdatePlaybackInfo();
				player.Open(entry.VideoPath);
				FocusPlayer();
				Tell((viewingImage ? "正在查看：" : "正在播放：") + entry.VideoPath);
			}
		});
	}

	private void OpenUntracked()
	{
		OpenFileDialog dialog = VideoDialog();
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}
		Safe(delegate
		{
			if (SaveEditor())
			{
				SaveProgress();
				ShowPlaybackPage();
				TryCreatePlayer();
				if (player == null)
				{
					throw new InvalidOperationException("播放组件未就绪，请重新构建（构建会自动准备依赖）。");
				}
				playing = entries.FirstOrDefault((MediaEntry e) => string.Equals(e.VideoPath, dialog.FileName, StringComparison.OrdinalIgnoreCase));
				currentVideoPath = dialog.FileName;
				UpdatePlaybackInfo();
				player.Open(dialog.FileName);
				FocusPlayer();
				Tell("临时打开；点击“收藏文件”可为文件创建收藏数据。");
			}
		});
	}

	private static OpenFileDialog VideoDialog(bool multiple = false)
	{
		return new OpenFileDialog
		{
			Title = "选择视频或图片",
			Multiselect = multiple,
			Filter = "视频和图片|*.mkv;*.mp4;*.avi;*.webm;*.mov;*.wmv;*.flv;*.m4v;*.ts;*.m2ts;*.mpg;*.mpeg;*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.ico;*.psd|视频文件|*.mkv;*.mp4;*.avi;*.webm;*.mov;*.wmv;*.flv;*.m4v;*.ts;*.m2ts;*.mpg;*.mpeg|图片和 PSD|*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.webp;*.tif;*.tiff;*.ico;*.psd|所有文件|*.*"
		};
	}

	private async void Collect()
	{
		if (scanning || !indexHealthy || !SaveEditor())
		{
			return;
		}
		OpenFileDialog openFileDialog = VideoDialog(multiple: true);
		if (openFileDialog.ShowDialog(this) != true)
		{
			return;
		}
		List<string> added = new List<string>();
		List<string> failures = new List<string>();
		string[] fileNames = openFileDialog.FileNames;
		foreach (string text in fileNames)
		{
			try
			{
				added.Add(library.Collect(text).MetadataPath);
			}
			catch (Exception ex)
			{
				failures.Add(text + "：" + ex.Message);
			}
		}
		await RefreshLibrary(scanRoots: false);
		ResetWatchers();
		MediaEntry mediaEntry = entries.FirstOrDefault((MediaEntry e) => added.Contains(e.MetadataPath));
		if (mediaEntry != null)
		{
			list.SelectedItem = mediaEntry;
		}
		Tell($"收藏完成：{added.Count} 个；失败：{failures.Count} 个。单击条目打开。");
		ShowErrors(failures);
	}

	private async void Import()
	{
		if (scanning || !indexHealthy || !SaveEditor())
		{
			return;
		}
		OpenFolderDialog openFolderDialog = new OpenFolderDialog
		{
			Title = "选择收藏所在目录（递归扫描附属数据）"
		};
		if (openFolderDialog.ShowDialog(this) == true)
		{
			if (!library.Index.ScanRoots.Contains<string>(openFolderDialog.FolderName, StringComparer.OrdinalIgnoreCase))
			{
				library.Index.ScanRoots.Add(openFolderDialog.FolderName);
			}
			await RefreshProjectLibrary(scanRoots: true, importOrphans: true);
			ResetWatchers();
		}
	}

	private Task RefreshLibrary(bool scanRoots)
	{
		return RefreshProjectLibrary(scanRoots, importOrphans: false);
	}

	private async Task RefreshProjectLibrary(bool scanRoots, bool importOrphans)
	{
		if (scanning || !indexHealthy || !SaveEditor())
		{
			return;
		}
		scanning = true;
		editor.IsEnabled = false;
		list.IsEnabled = false;
		Tell("正在读取收藏数据…");
		string selectionPath = selected?.MetadataPath;
		string playingPath = playing?.MetadataPath;
		SaveProgress();
		try
		{
			HashSet<string> paths = library.Index.Entries.Select((IndexEntry e) => e.MetadataPath).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
			string[] roots = library.Index.ScanRoots.ToArray();
			ProjectOwnership ownership = library.Ownership();
			(List<MediaEntry>, List<string>) tuple = await Task.Run(delegate
			{
				List<string> list = new List<string>();
				if (scanRoots)
				{
					string[] array = roots;
					for (int i = 0; i < array.Length; i++)
					{
						ScanResult scanResult = Library.Scan(array[i]);
						paths.UnionWith(scanResult.Paths);
						list.AddRange(scanResult.Errors);
					}
				}
				List<MediaEntry> list2 = new List<MediaEntry>();
				foreach (string item in paths)
				{
					try
					{
						if (!File.Exists(item))
						{
							list.Add("附属文件离线（索引已保留）：" + item);
						}
						else
						{
							MediaEntry mediaEntry = Library.Read(item);
							if (importOrphans || library.CanAutoImport(mediaEntry))
							{
								library.EnsureAvailable(mediaEntry.VideoPath, mediaEntry, ownership);
								try
								{
									if (Library.DiscoverCover(mediaEntry))
									{
										Library.Save(mediaEntry);
									}
								}
								catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
								{
									mediaEntry = Library.Read(item);
								}
								list2.Add(mediaEntry);
							}
						}
					}
					catch (ProjectConflictException)
					{
					}
					catch (Exception ex4)
					{
						list.Add(item + "：" + ex4.Message);
					}
				}
				return (loaded: list2, errors: list);
			});
			foreach (MediaEntry item2 in tuple.Item1)
			{
				library.Track(item2, ownership);
			}
			entries.Clear();
			entries.AddRange(tuple.Item1);
			library.MergeTags(entries);
			library.SaveIndex();
			playing = ((playingPath == null) ? null : entries.FirstOrDefault((MediaEntry e) => e.MetadataPath.Equals(playingPath, StringComparison.OrdinalIgnoreCase)));
			if (playing == null && currentVideoPath != null)
			{
				playing = entries.FirstOrDefault((MediaEntry e) => e.VideoPath.Equals(currentVideoPath, StringComparison.OrdinalIgnoreCase));
			}
			RefreshTagChoices();
			UpdatePlaybackInfo();
			ApplyFilters();
			list.SelectedItem = entries.FirstOrDefault((MediaEntry e) => e.MetadataPath == selectionPath);
			int num = (from e in entries
				group e by e.Data.Id).Count((IGrouping<Guid, MediaEntry> g) => g.Count() > 1);
			Tell($"已加载 {entries.Count} 条，文件离线 {entries.Count((MediaEntry e) => !e.Online)} 条，同 ID 多位置 {num} 组，需留意 {tuple.Item2.Count} 项。" + ((num > 0) ? " 副本分别保留，编辑仅作用于当前目录。" : " 单击条目打开。"));
			if (scanRoots)
			{
				ShowErrors(tuple.Item2);
			}
		}
		catch (Exception ex)
		{
			Tell("读取失败：" + ex.Message);
		}
		finally
		{
			scanning = false;
			editor.IsEnabled = selected != null;
			list.IsEnabled = true;
		}
	}

	private void RefreshTagChoices()
	{
		string[] array = library.Tags.Concat(entries.SelectMany((MediaEntry e) => e.Data.Tags)).Distinct<string>(StringComparer.Ordinal).ToArray();
		includedTags.IntersectWith(array);
		excludedTags.IntersectWith(array);
		tagChoices.Children.Clear();
		string[] array2 = array;
		foreach (string tag in array2)
		{
			Button button = Button((excludedTags.Contains(tag) ? "− " : (includedTags.Contains(tag) ? "✓ " : "")) + tag, delegate
			{
				ToggleTag(tag, exclude: false);
			});
			button.Tag = tag;
			button.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
			button.ToolTip = "单击包含；右键排除；再次点击取消";
			button.Background = new SolidColorBrush(excludedTags.Contains(tag) ? Color.FromRgb(87, 102, 182) : (includedTags.Contains(tag) ? Color.FromRgb(185, 53, 96) : Color.FromRgb(254, 98, 142)));
			button.PreviewMouseRightButtonUp += delegate(object _, MouseButtonEventArgs e)
			{
				ToggleTag(tag, exclude: true);
				e.Handled = true;
			};
			tagChoices.Children.Add(button);
		}
		Button button2 = Button("+", delegate
		{
			ShowAddTag(assign: false);
		});
		button2.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
		tagChoices.Children.Add(button2);
		Button button3 = Button("−", ShowDeleteTags);
		button3.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
		tagChoices.Children.Add(button3);
	}

	private void ToggleTag(string tag, bool exclude)
	{
		if (!dirty || SaveEditor())
		{
			HashSet<string> hashSet = (exclude ? excludedTags : includedTags);
			(exclude ? includedTags : excludedTags).Remove(tag);
			if (!hashSet.Add(tag))
			{
				hashSet.Remove(tag);
			}
			RefreshTagChoices();
			ApplyFilters();
		}
	}

	private void ApplyFilters()
	{
		if (updating || (dirty && !SaveEditor()))
		{
			return;
		}
		string previous = selected?.MetadataPath;
		string query = search.Text.Trim();
		updating = true;
		list.ItemsSource = (from e in entries
			where (favorites.IsChecked != true || e.Data.Favorite) && includedTags.All((string tag) => e.Data.Tags.Contains(tag)) && !excludedTags.Any((string tag) => e.Data.Tags.Contains(tag)) && (query.Length == 0 || (e.Title + " " + e.Data.Review + " " + e.TagsText).Contains(query, StringComparison.OrdinalIgnoreCase))
			orderby e.Title
			select e).ToList();
		list.SelectedItem = entries.FirstOrDefault((MediaEntry e) => e.MetadataPath == previous && list.Items.Contains(e));
		updating = false;
		LoadEditor(playbackPage ? playing : (list.SelectedItem as MediaEntry));
	}

	private void SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!updating && !playbackPage)
		{
			if (!SaveEditor())
			{
				updating = true;
				list.SelectedItem = selected;
				updating = false;
			}
			else
			{
				LoadEditor(list.SelectedItem as MediaEntry);
			}
		}
	}

	private void LoadEditor(MediaEntry? entry)
	{
		updating = true;
		selected = entry;
		title.Text = entry?.Data.Title ?? "";
		editingTags.Clear();
		if (entry != null)
		{
			editingTags.UnionWith(entry.Data.Tags);
		}
		review.Text = entry?.Data.Review ?? "";
		pathLabel.Text = entry?.VideoPath ?? "选中收藏后可编辑资料";
		pathLabel.ToolTip = entry?.MetadataPath;
		editor.IsEnabled = entry != null;
		RefreshEditorTags();
		AttachEditor();
		dirty = false;
		updating = false;
	}

	private bool SaveEditor()
	{
		if (!dirty || selected == null)
		{
			return true;
		}
		try
		{
			if (string.IsNullOrWhiteSpace(title.Text))
			{
				throw new InvalidDataException("标题不能为空。");
			}
			MediaEntry mediaEntry = new MediaEntry
			{
				MetadataPath = selected.MetadataPath,
				Revision = selected.Revision,
				Data = JsonSerializer.Deserialize<MediaData>(JsonSerializer.Serialize(selected.Data, Library.Json), Library.Json)
			};
			mediaEntry.Data.Title = title.Text.Trim();
			mediaEntry.Data.Tags = editingTags.ToList();
			mediaEntry.Data.Review = review.Text;
			Library.Save(mediaEntry);
			selected.Data = mediaEntry.Data;
			selected.Revision = mediaEntry.Revision;
			dirty = false;
			DetachEditor();
			list.Items.Refresh();
			UpdatePlaybackInfo();
			Tell("已保存到 " + selected.MetadataPath);
			RefreshTagChoices();
			return true;
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, ex.Message + "\n\n编辑框中的内容已保留。若存在外部修改，请先复制当前评语，再关闭窗口放弃本次编辑，重新打开后核对。", "未能保存", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return false;
		}
	}

	private void DeleteSelected()
	{
		MediaEntry entry = selected;
		if (entry == null || scanning || !indexHealthy || MessageBox.Show(this, "确认删除“" + entry.Title + "”？\n\n将从软件中移除，并删除对应的资料 JSON：\n" + entry.MetadataPath + "\n\n视频或图片原文件会保留。", "确认删除", MessageBoxButton.OKCancel, MessageBoxImage.Exclamation) != MessageBoxResult.OK)
		{
			return;
		}
		Safe(delegate
		{
			library.Delete(entry);
			dirty = false;
			editingPath = null;
			if (playing == entry)
			{
				playing = null;
			}
			entries.Remove(entry);
			DetachEditor();
			LoadEditor(null);
			ApplyFilters();
			UpdatePlaybackInfo();
			ResetWatchers();
			Tell("已移除收藏并删除资料 JSON；原文件已保留。");
		});
	}

	private void Relink()
	{
		if (selected == null || !SaveEditor())
		{
			return;
		}
		OpenFileDialog dialog = VideoDialog();
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}
		Safe(delegate
		{
			string relativePath = Path.GetRelativePath(Path.GetDirectoryName(selected.MetadataPath), dialog.FileName);
			Library.ResolveVideo(selected.MetadataPath, relativePath);
			library.EnsureAvailable(dialog.FileName, File.Exists(dialog.FileName + ".jkmeta.json") ? Library.Read(dialog.FileName + ".jkmeta.json") : null);
			if (MessageBox.Show(this, "将当前收藏关联到：\n" + dialog.FileName + "\n\n跨目录迁移请使用“导入文件夹”。", "重新关联", MessageBoxButton.OKCancel) == MessageBoxResult.OK)
			{
				selected.Data.Media.RelativePath = relativePath;
				selected.Data.Media.Size = new FileInfo(dialog.FileName).Length;
				Library.Save(selected);
				library.Track(selected);
				library.SaveIndex();
				LoadEditor(selected);
				list.Items.Refresh();
				Tell("文件关联已更新。");
			}
		});
	}

	private void Reveal()
	{
		if (selected != null)
		{
			Safe(delegate
			{
				Process.Start(new ProcessStartInfo("explorer.exe")
				{
					UseShellExecute = true,
					ArgumentList = { Path.GetDirectoryName(selected.MetadataPath) }
				});
			});
		}
	}

	private void ResetWatchers()
	{
		foreach (FileSystemWatcher watcher in watchers)
		{
			watcher.Dispose();
		}
		watchers.Clear();
		HashSet<string> hashSet = library.Index.ScanRoots.Where(Directory.Exists).ToHashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (MediaEntry entry in entries)
		{
			string parent = Path.GetDirectoryName(entry.MetadataPath);
			if (Directory.Exists(parent) && !hashSet.Any((string root) => parent.Equals(root, StringComparison.OrdinalIgnoreCase) || parent.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
			{
				hashSet.Add(parent);
			}
		}
		foreach (string item in hashSet)
		{
			try
			{
				FileSystemWatcher fileSystemWatcher = new FileSystemWatcher(item)
				{
					IncludeSubdirectories = true,
					NotifyFilter = (NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite)
				};
				fileSystemWatcher.Changed += Changed;
				fileSystemWatcher.Created += Changed;
				fileSystemWatcher.Deleted += Changed;
				fileSystemWatcher.Renamed += Changed;
				fileSystemWatcher.Error += delegate
				{
					filesystemChanged = true;
				};
				fileSystemWatcher.EnableRaisingEvents = true;
				watchers.Add(fileSystemWatcher);
			}
			catch (Exception ex)
			{
				Tell("部分目录无法监视，可手动刷新：" + ex.Message);
			}
		}
	}

	private void Changed(object sender, FileSystemEventArgs e)
	{
		if (e.FullPath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || e.FullPath.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		if (e is RenamedEventArgs e2 && e2.OldFullPath.EndsWith(".jkmeta.json", StringComparison.OrdinalIgnoreCase))
		{
			changedPaths[e2.OldFullPath] = 0;
		}
		if (e.FullPath.EndsWith(".jkmeta.json", StringComparison.OrdinalIgnoreCase))
		{
			changedPaths[e.FullPath] = 0;
			return;
		}
		WatcherChangeTypes changeType = e.ChangeType;
		if ((changeType == WatcherChangeTypes.Deleted || changeType == WatcherChangeTypes.Renamed) ? true : false)
		{
			filesystemChanged = true;
		}
	}

	private void ShowErrors(List<string> errors)
	{
		if (errors.Count > 0)
		{
			MessageBox.Show(this, string.Join("\n\n", errors.Take(12)) + ((errors.Count > 12) ? $"\n…另有 {errors.Count - 12} 项" : ""), "导入 / 追踪报告", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		}
	}

	private void OnClosing(object? sender, CancelEventArgs e)
	{
		if (scanning)
		{
			Tell("目录读取尚未结束，请稍候再关闭窗口。");
			e.Cancel = true;
			return;
		}
		if (!SaveEditor() && MessageBox.Show(this, "有未保存的编辑。仍然退出并放弃本次编辑？", "退出", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) != MessageBoxResult.Yes)
		{
			e.Cancel = true;
			return;
		}
		if (!dirty)
		{
			SaveProgress();
		}
		ReleaseSeekKeys();
		if (indexHealthy)
		{
			Safe(delegate
			{
				ReadStep();
				library.SaveSettings();
			});
		}
		timer.Stop();
		rescanTimer.Stop();
		foreach (FileSystemWatcher watcher in watchers)
		{
			watcher.Dispose();
		}
		player?.Dispose();
		player = null;
	}
}
