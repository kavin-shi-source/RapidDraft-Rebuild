using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using RapidDraft.Bridge;
using RapidDraft.Core.Corel;
using RapidDraft.Core.Dimension;
using RapidDraft.Core.Document;
using RapidDraft.Core.Export;
using RapidDraft.Core.Geometry;
using RapidDraft.Core.Hatch;
using RapidDraft.Core.Rendering;
using RapidDraft.Core.Serialization;
using RapidDraft.Core.Settings;

namespace RapidDraft.App;

public partial class MainWindow : Window
{
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions();

    private ContourDocument? _document;
    private DimensionStyle _defaults = new();
    private DimensionStyle _dimensionStyle = new();
    private IReadOnlyList<ExportLayerInfo> _layers = LayerLibrary.Defaults();
    private BridgeClient? _bridge;

    private readonly Func<MessageBoxResult> _askBeforeLeaving;

    public MainWindow() : this(null) { }

    internal MainWindow(Func<MessageBoxResult>? askBeforeLeaving)
    {
        _askBeforeLeaving = askBeforeLeaving ?? (() => MessageBox.Show(this,
            "当前图纸有未保存的更改，是否先保存？选择“否”会放弃更改。",
            "3AD", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel));
        InitializeComponent();
        RapidDraft.Branding.WindowBranding.TryApply(this);
        Canvas.SetAppearance(AppConfiguration.ReadJson<AppearanceSettings>("appearance.json"));
        _dimensionStyle = AppConfiguration.ReadJson<DimensionStyle>("dimension-style.json");
        if (!_dimensionStyle.IsValid()) _dimensionStyle = new DimensionStyle();
        _defaults = _dimensionStyle.Copy();
        Canvas.SetDimensionStyle(_dimensionStyle);
        _layers = LayerLibrary.Load();
        Canvas.DrawingLayersChanged += RefreshLayerCombo;
        LayerCombo.DisplayMemberPath = "Name";
        Canvas.SetLayerDefaults(_layers);
        RefreshLayerCombo();
        PopulateAlignCombo();
        PreviewKeyDown += Window_PreviewKeyDown;
        Canvas.RevisionChanged += UpdateProjectTitle;
        Closing += (sender, args) =>
        {
            if (!args.Cancel && !ConfirmLeave(null, out _)) args.Cancel = true;
        };
        Canvas.DimensionTextEditRequested += EditDimensionText;
        Canvas.DimensionLayoutStatus += message => StatusText.Text = message;
        Canvas.DrawingStatus += message => StatusText.Text = message;
        AvoidOverlapToggle.IsChecked = _dimensionStyle.AvoidTextOverlap;
    }

    internal void VerifyStartupCommands()
    {
        RapidDraft.Branding.WindowBranding.VerifyAssets(this);
        if (!IsLoaded || !IsEnabled || !DrawLineButton.IsEnabled)
            throw new InvalidOperationException("Main window or drawing command is not enabled.");
        SetTool(CanvasTool.Text);
        if (!HasDocument) throw new InvalidOperationException("Text tool did not establish a project.");
        Canvas.Scene.Texts.Add(new RapidDraft.Core.Annotation.TextItem { Id = "smoke", Value = "3AD" });
        DrawLineButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, DrawLineButton));
        if (!StatusText.Text.StartsWith("直线：", StringComparison.Ordinal))
            throw new InvalidOperationException("Drawing button did not enter line command: " + StatusText.Text);
        Canvas.SubmitModelPoint(new PointF(10, 20));
        Canvas.SubmitModelPoint(new PointF(1010, 20));
        if (Canvas.EffectiveModel.Polylines.Count != 1)
            throw new InvalidOperationException("Drawing command failed to create a line.");
        var original = Canvas.Scene;
        var broken = new ProjectFile();
        broken.Scene.Dimensions.Add(new DimensionItem { Kind = "unsupported" });
        try
        {
            ReplaceProject(broken, "invalid");
            throw new InvalidOperationException("Invalid project was accepted.");
        }
        catch (InvalidDataException) { }
        if (!ReferenceEquals(original, Canvas.Scene) || Canvas.Scene.Texts.Count != 1)
            throw new InvalidOperationException("Replacement lost the active drawing.");
        Canvas.Undo();
        if (Canvas.EffectiveModel.Polylines.Count != 0 || Canvas.Scene.Texts.Count != 1)
            throw new InvalidOperationException("Undo did not preserve the original annotations.");
        Canvas.Redo();
        if (Canvas.EffectiveModel.Polylines.Count != 1)
            throw new InvalidOperationException("Redo failed after rejected replacement.");
        SelectTool.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, SelectTool));
        string directory = Directory.CreateTempSubdirectory("3AD-project-").FullName;
        try
        {
            string path = Path.Combine(directory, "startup.rdproj");
            if (!IsModified) throw new InvalidOperationException("Edits were not tracked.");
            WriteProject(path);
            Canvas.Undo();
            if (!IsModified) throw new InvalidOperationException("Undo should leave save point.");
            Canvas.Redo();
            if (IsModified) throw new InvalidOperationException("Redo did not restore save point.");
            CreateBlankDrawing();
            LoadFile(path);
            if (IsModified || Canvas.Scene.Texts.Count != 1 || Canvas.EffectiveModel.Polylines.Count != 1)
                throw new InvalidOperationException("Startup project did not round-trip.");
            var before = Canvas.Scene;
            Canvas.SetTool(CanvasTool.DrawLine);
            Canvas.SubmitModelPoint(new PointF(0, 500));
            Canvas.SubmitModelPoint(new PointF(1000, 500));
            if (ConfirmLeave(null, out _) || !IsModified)
                throw new InvalidOperationException("Cancelled close lost the current drawing.");
            OpenProjectFile(path);
            if (!ReferenceEquals(before, Canvas.Scene) || IsModified || Canvas.EffectiveModel.Polylines.Count != 2 ||
                ProjectSerializer.ReadVersion(path).File.Scene.DrawnPaths.Count != 2)
                throw new InvalidOperationException("Saved drawing was replaced with a stale candidate.");
            VerifySelectionAndReview();
        }
        finally { Directory.Delete(directory, true); }
    }

    private static void VerifySelectionAndReview()
    {
        var canvas = new ContourCanvas();
        var line = DrawingPathEditor.Create(new PointF[] { new(0, 50), new(100, 50) }, false)!;
        canvas.Scene.DrawnPaths.Add(line);
        canvas.Scene.Hatches.Add(new HatchItem
        {
            Id = "test-fill", Pattern = PatHatchPatterns.Solid(),
            Region = { new(0,0), new(100,0), new(100,100), new(0,100) }
        });
        canvas.SetModel(new RenderModel());
        canvas.SelectAtModel(new(50, 50), 1, false);
        if (!canvas.SelectedIds.Contains(line.PathId) || !canvas.CyclePick() || canvas.SelectedIds.Count != 0)
            throw new InvalidOperationException("Contour/fill selection order failed.");
        canvas.DeleteSelected();
        if (canvas.Scene.Hatches.Count != 0 || canvas.EffectiveModel.Polylines.Count != 1)
            throw new InvalidOperationException("Tab did not select the underlying fill.");
        canvas.Undo();
        canvas.SelectAtModel(new(50, 50), 1, false);
        canvas.AssignLayerToSelection("thin");
        var layers = LayerLibrary.Defaults();
        layers[0].Visible = false;
        canvas.UpdateLayerDefinitions(layers);
        if (!canvas.Scene.NeedsGeometryReview) throw new InvalidOperationException("Hidden geometry missed review.");
        canvas.AcceptGeometryReview();
        if (canvas.Scene.NeedsGeometryReview) throw new InvalidOperationException("Review was not recorded.");
        canvas.Undo();
        if (!canvas.Scene.NeedsGeometryReview) throw new InvalidOperationException("Review undo failed.");
    }

    private void PopulateAlignCombo()
    {
        (string Label, AlignCommand Cmd)[] items =
        {
            ("左对齐", AlignCommand.Left), ("水平居中", AlignCommand.CenterX), ("右对齐", AlignCommand.Right),
            ("上对齐", AlignCommand.Top), ("垂直居中", AlignCommand.CenterY), ("下对齐", AlignCommand.Bottom),
            ("水平分布", AlignCommand.DistributeX), ("垂直分布", AlignCommand.DistributeY)
        };
        foreach ((string label, AlignCommand cmd) in items)
        {
            AlignCombo.Items.Add(new ComboBoxItem { Content = label, Tag = cmd });
        }
        AlignCombo.SelectedIndex = 0;
    }

    private void AlignButton_Click(object sender, RoutedEventArgs e)
    {
        if (AlignCombo.SelectedItem is ComboBoxItem item && item.Tag is AlignCommand cmd)
        {
            Canvas.AlignSelected(cmd);
            StatusText.Text = $"已应用「{item.Content}」。";
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Canvas.CancelCommand();
            SetTool(CanvasTool.Select);
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is TextBoxBase &&
            !(e.Key == Key.S && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))) return;
        if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None &&
            Canvas.IsKeyboardFocusWithin && Canvas.CyclePick())
        {
            e.Handled = true;
            return;
        }
        if (e.Key == Key.F8) { OrthoToggle.IsChecked = !Canvas.OrthoEnabled; Canvas.SetOrtho(OrthoToggle.IsChecked == true); e.Handled = true; return; }
        if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
        { StatusText.Text = Canvas.CopyGeometryToClipboard() ? "已复制选中轮廓到内部剪贴板。" : "请先选中轮廓。"; e.Handled = true; return; }
        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
        { StartDrawingTool(CanvasTool.PastePaths); e.Handled = true; return; }
        if (e.Key == Key.Enter && Canvas.FinishDrawingPolyline(false)) { e.Handled = true; return; }
        if (e.Key == Key.Z && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            Canvas.Undo();
            SetTool(CanvasTool.Select);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Y && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            Canvas.Redo();
            SetTool(CanvasTool.Select);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.S && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            SaveProject(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            e.Handled = true;
            return;
        }
        if (e.Key == Key.O && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            OpenProject();
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            switch (e.Key)
            {
                case Key.S: SetTool(CanvasTool.Select); e.Handled = true; break;
                case Key.D: SetTool(CanvasTool.Dimension); e.Handled = true; break;
                case Key.T: SetTool(CanvasTool.Text); e.Handled = true; break;
                case Key.L: SetTool(CanvasTool.Leader); e.Handled = true; break;
                case Key.H: SetTool(CanvasTool.Hatch); e.Handled = true; break;
                case Key.F: Canvas.FitToView(); e.Handled = true; break;
                case Key.Delete: Canvas.DeleteSelected(); e.Handled = true; break;
            }
        }
    }

    /// <summary>载入场景 JSON；失败弹窗提示并开空画布，不崩溃。</summary>
    public void LoadFile(string path)
    {
        try
        {
            if (string.Equals(Path.GetExtension(path), ".rdproj", StringComparison.OrdinalIgnoreCase))
            {
                OpenProjectFile(path);
                return;
            }
            string json = File.ReadAllText(path);
            using var root = JsonDocument.Parse(json);
            if (!root.RootElement.TryGetProperty("polylines", out _) &&
                !root.RootElement.TryGetProperty("colorPlanAssets", out _) &&
                !root.RootElement.TryGetProperty("drawingObjects", out _))
                throw new InvalidDataException("无法识别轮廓 JSON。工程文件请使用 .rdproj 扩展名。");
            var doc = JsonSerializer.Deserialize<ContourDocument>(json, Json)
                ?? throw new InvalidDataException("文档内容为空。");
            LoadDocument(doc, Path.GetFileName(path));
        }
        catch (Exception ex)
        {
            MessageBox.Show("加载失败：" + ex.Message, "RapidDraft",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            StatusText.Text = "加载失败";
        }
    }

    public bool HasDocument=>_document!=null;
    public void SetImportStatus(string message)=>StatusText.Text=message;
    public void AppendProjection(ContourDocument doc)
    {
        int count=Canvas.AppendProjection(RenderModel.From(doc));
        Canvas.FitToView();
        StatusText.Text=$"已追加 {count} 条独立投影轮廓（原图及标注保留）。";
    }

    /// <summary>直接载入文档对象（供 --mesh 等非 JSON 入口使用）。</summary>
    public void LoadDocument(ContourDocument doc, string name)
    {
        var file = new ProjectFile { Source = doc };
        file.Scene.Dimensions.AddRange(ProjectionDimensions.ToDimensions(doc, _defaults.DefaultTextSize));
        ReplaceProject(file, $"已加载：{name}");
    }

    private void ReplaceProject(ProjectFile file, string status, string? path = null, bool blank = false, string? diskVersion = null)
    {
        var next = PreparedProject.Prepare(file, _defaults, _layers);
        if (!ConfirmLeave(path, out bool savedSameFile) || savedSameFile) return;
        _document = file.Source;
        _dimensionStyle = next.Style;
        Canvas.SetDimensionStyle(next.Style);
        AvoidOverlapToggle.IsChecked = next.Style.AvoidTextOverlap;
        Canvas.SetScene(file.Scene);
        Canvas.SetModel(next.Model);
        Canvas.FitToView(next.Extent);
        _projectPath = path;
        _diskVersion = diskVersion;
        if ((path != null || blank) && next.RepairedIds == 0) MarkSaved();
        else
        {
            _savedRevision = -1;
            UpdateProjectTitle();
        }
        StatusText.Text = next.RepairedIds == 0 ? status : $"{status}。已修复 {next.RepairedIds} 个标注标识，请重新保存。";
    }

    private void EnsureDrawing()
    {
        if (_document == null)
            CreateBlankDrawing();
    }

    private void CommandInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }
        string text = CommandInput.Text;
        CommandInput.Clear();
        if (string.IsNullOrWhiteSpace(text) && Canvas.FinishDrawingPolyline(false)) { e.Handled = true; return; }
        if (NumericInput.TryParsePoint(text, Canvas.CommandOrigin, out PointF point) || Canvas.TryDirectionalInput(text, out point))
        {
            EnsureDrawing();
            Canvas.SubmitModelPoint(point);
            StatusText.Text = $"已输入点：({point.X:0.##}, {point.Y:0.##})";
        }
        else
        {
            StatusText.Text = "无效坐标输入（支持 x,y / @dx,dy / len<角度；直线、折线、移动及复制可输入鼠标方向长度）。";
        }
    }

    private void CreateBlankDrawing() => ReplaceProject(new ProjectFile
    {
        Source = new ContourDocument { Unit = "mm", Source = "手工绘图" },
        DimensionStyle = _dimensionStyle.Copy()
    }, "空白图纸", blank: true);

    private void NewDrawing_Click(object sender, RoutedEventArgs e) => CreateBlankDrawing();

    private void DrawingTool_Click(object sender, RoutedEventArgs e) => StartDrawingTool(Enum.Parse<CanvasTool>((string)((Button)sender).Tag));

    private void StartDrawingTool(CanvasTool tool)
    {
        if (!Canvas.CanStartDrawingTool(tool))
        {
            string message = tool == CanvasTool.PastePaths ? "请先复制轮廓，再粘贴。" : "请先选择适合该命令的轮廓；修剪、延伸、拉伸、偏移需要一条独立直线。";
            StatusText.Text = message;
            MessageBox.Show(this, message, "3AD", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SetTool(tool);
        Canvas.Focus();
    }

    private void OrthoToggle_Click(object sender, RoutedEventArgs e) => Canvas.SetOrtho(OrthoToggle.IsChecked == true);
    private void ClosePolyline_Click(object sender, RoutedEventArgs e) => Canvas.FinishDrawingPolyline(true);
    private void CopyClipboard_Click(object sender, RoutedEventArgs e) => StatusText.Text = Canvas.CopyGeometryToClipboard() ? "已复制轮廓。" : "请先选择轮廓。";
    private void DeleteGeometry_Click(object sender, RoutedEventArgs e) { Canvas.DeleteSelected(); StatusText.Text = "已删除选中内容；请复核关联标注及填充。"; }

    private void JoinPaths_Click(object sender, RoutedEventArgs e)
    {
        SetTool(CanvasTool.Select);
        StatusText.Text = Canvas.JoinSelectedPaths() ? "已合并轮廓。" : "无法合并：请选择同一视图、同一图层、端点相接且无分叉的开放折线。";
    }

    private void CornerPaths_Click(object sender, RoutedEventArgs e)
    {
        SetTool(CanvasTool.Select);
        bool fillet = (string)((Button)sender).Tag == "fillet";
        var dialog = new TextInputDialog(fillet ? "输入圆角半径（mm）" : "输入等距倒角长度（mm）", "100", "选择两条共端点直线；两条线须属于同一视图和图层。") { Owner = this };
        if (dialog.ShowDialog() != true) return;
        StatusText.Text = DimensionDialogFields.TryNumber(dialog.Value,out float amount) && Canvas.CornerSelected(amount,fillet)
            ? "已完成角部编辑。" : "无法生成角部：请检查直线连接、图层或尺寸。";
    }

    private void RepairPaths_Click(object sender, RoutedEventArgs e)
    {
        SetTool(CanvasTool.Select);
        if (MessageBox.Show("将选中的首尾相距不超过 1mm 的开放折线闭合；可能改变有意保留的小间隙。是否继续？","几何修复",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        StatusText.Text=$"已闭合 {Canvas.RepairSelectedPaths()} 条轮廓。";
    }

    private void HatchOptions_Click(object sender,RoutedEventArgs e)
    {
        var dialog=new HatchOptionsDialog{Owner=this};
        if(dialog.ShowDialog()!=true)return;
        Canvas.SetHatchOptions(dialog.Pattern,dialog.ScaleValue,dialog.RotationValue);SetTool(CanvasTool.Hatch);
    }

    private void FitButton_Click(object sender, RoutedEventArgs e) => Canvas.FitToView();

    private void GridToggle_Click(object sender, RoutedEventArgs e) => Canvas.SetGridVisible(GridToggle.IsChecked == true);

    private void SnapToggle_Click(object sender, RoutedEventArgs e) => Canvas.SetSnapEnabled(SnapToggle.IsChecked == true);

    private void ToolButton_Click(object sender, RoutedEventArgs e)
    {
        var btn = (ToggleButton)sender;
        if (btn.IsChecked != true)
        {
            btn.IsChecked = true; // 当前工具不可取消，需切换到其它工具
            return;
        }
        var tool = Enum.Parse<CanvasTool>((string)btn.Tag);
        if (tool == CanvasTool.DetailView)
        {
            var dialog = new DetailOptionsDialog { Owner = this };
            if (dialog.ShowDialog() != true) { btn.IsChecked = false; return; }
            Canvas.SetDetailOptions(dialog.Factor,dialog.Label);
        }
        SetTool(tool);
    }

    private void SetTool(CanvasTool tool)
    {
        if (tool != CanvasTool.Select) EnsureDrawing();
        SelectTool.IsChecked = tool == CanvasTool.Select;
        DimensionTool.IsChecked = tool == CanvasTool.Dimension;
        HorizontalTool.IsChecked = tool == CanvasTool.HorizontalDimension;
        VerticalTool.IsChecked = tool == CanvasTool.VerticalDimension;
        RadiusTool.IsChecked = tool == CanvasTool.Radius;
        DiameterTool.IsChecked = tool == CanvasTool.Diameter;
        AngleTool.IsChecked = tool == CanvasTool.Angle;
        ArcLengthTool.IsChecked = tool == CanvasTool.ArcLength;
        ContinuousTool.IsChecked = tool == CanvasTool.ContinuousDimension;
        DetailViewTool.IsChecked = tool == CanvasTool.DetailView;
        TextTool.IsChecked = tool == CanvasTool.Text;
        LeaderTool.IsChecked = tool == CanvasTool.Leader;
        HatchTool.IsChecked = tool == CanvasTool.Hatch;
        Canvas.SetTool(tool);
        StatusText.Text = tool switch
        {
            CanvasTool.DrawLine => "直线：选择起点、终点。",
            CanvasTool.DrawPolyline => "多段线：依次选点，右键或 Enter 完成，闭合折线按钮闭合。",
            CanvasTool.DrawRectangle => "矩形：选择两个对角点。",
            CanvasTool.DrawCircle => "圆：选择圆心、半径点。",
            CanvasTool.DrawEllipse => "椭圆：选择中心、轴向外接矩形角点。",
            CanvasTool.DrawArc => "圆弧：依次选择起点、中间点、终点。",
            CanvasTool.RotatePaths => "旋转：选择旋转中心，再选角度方向（相对世界 X 正轴）。",
            CanvasTool.MirrorPaths => "镜像：选取镜像轴上的两点（替换原轮廓）。",
            CanvasTool.OffsetPath => "偏移：点击平行线经过的位置，保留原线。",
            CanvasTool.TrimPath => "修剪：点目标线要裁去的一端，再点交叉边界直线。",
            CanvasTool.ExtendPath => "延伸：点需要延伸的一端，再点边界直线。",
            CanvasTool.StretchPath => "拉伸端点：选择端点，再点新位置。",
            CanvasTool.MovePaths => "移动：指定基点及目标点。",
            CanvasTool.CopyPaths => "复制：指定基点及目标点。",
            CanvasTool.PastePaths => "粘贴：点击放置位置。",
            CanvasTool.Dimension => "标注：点两个测量点，再点一次放置尺寸线。",
            CanvasTool.HorizontalDimension => "水平标注：选择两个测量点，再放置尺寸线。",
            CanvasTool.VerticalDimension => "垂直标注：选择两个测量点，再放置尺寸线。",
            CanvasTool.ContinuousDimension => "连续标注：两测量点 → 放置共同尺寸线 → 后续测量点。Esc 结束。",
            CanvasTool.DetailView => "局部详图：圆心 → 半径点 → 放置位置；详图为放大副本，请勿将副本长度当实际尺寸。",
            CanvasTool.Radius => "半径：点圆心，再点弧上一点。",
            CanvasTool.Diameter => "直径：点圆心，再点弧上一点。",
            CanvasTool.Angle => "角度：顶点 → 两射线端点 → 放置尺寸弧。",
            CanvasTool.ArcLength => "弧长：依次点弧的起点、中点、终点。",
            CanvasTool.Text => "文本：点击放置位置，输入文字。",
            CanvasTool.Leader => "引线：依次点各折点，右键结束并输入文字。",
            CanvasTool.Hatch => "填充：点击封闭区域内部，自动识别边界及孔洞。",
            _ => "选择：点击/框选轮廓，右键平移，滚轮缩放。"
        };
    }

    private void FrameButton_Click(object sender, RoutedEventArgs e)
    {
        if (_document == null)
        {
            StatusText.Text = "没有内容，无法添加图框。";
            return;
        }
        var dialog = new FrameOptionsDialog(Canvas.SelectedIds.Count > 0) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            StatusText.Text = Canvas.AddStructuredFrame(dialog.Frame,dialog.SelectedOnly,dialog.ModelMarginMm)
                ? "已添加图框及标题栏。实际 PDF 比例仍由导出设置决定。" : "没有可用的选择范围。";
        }
    }

    private string? _projectPath;
    private string? _diskVersion;
    private long _savedRevision = -1;
    private string? _savedStyle;

    private bool IsModified => HasDocument && (_savedRevision != Canvas.Revision ||
        _savedStyle != JsonSerializer.Serialize(_dimensionStyle));

    private void UpdateProjectTitle()
    {
        Title = $"kavin_shi‘s 3AD — {_projectPath ?? "未命名图纸"}{(IsModified ? " *" : "")}";
    }

    private void MarkSaved()
    {
        _savedRevision = Canvas.Revision;
        _savedStyle = JsonSerializer.Serialize(_dimensionStyle);
        UpdateProjectTitle();
    }

    private bool ConfirmLeave(string? opening, out bool savedSameFile)
    {
        savedSameFile = false;
        if (!IsModified) return true;
        var choice = _askBeforeLeaving();
        if (choice == MessageBoxResult.No) return true;
        if (choice != MessageBoxResult.Yes || !SaveProject(false, opening)) return false;
        // The candidate was read before saving. Preserve the live drawing and its history.
        savedSameFile = opening != null && ProjectSerializer.SamePath(_projectPath, opening);
        return true;
    }

    private bool SaveProject(bool saveAs = false, string? opening = null)
    {
        if (_document == null)
        {
            StatusText.Text = "没有可保存的内容。";
            return false;
        }
        try
        {
            string? path = _projectPath;
            if (saveAs || path == null)
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "保存工程",
                    Filter = "RapidDraft 工程 (*.rdproj)|*.rdproj",
                    DefaultExt = ".rdproj",
                    FileName = path == null ? "drawing" : Path.GetFileName(path),
                    InitialDirectory = path == null ? "" : Path.GetDirectoryName(path) ?? ""
                };
                if (dialog.ShowDialog(this) != true) return false;
                path = dialog.FileName;
            }
            if (ProjectSerializer.ConflictsWithOpen(_projectPath, opening, path))
            {
                MessageBox.Show(this, "不能覆盖即将打开的工程，请先另存为其他文件。", "3AD");
                return false;
            }
            WriteProject(path);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "保存失败：" + ex.Message, "3AD", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "保存失败，保留当前工程。";
            return false;
        }
    }

    private void WriteProject(string path)
    {
        string full = Path.GetFullPath(path);
        var file = new ProjectFile { Source = _document!, Scene = Canvas.Scene, DimensionStyle = _dimensionStyle };
        string? expected = ProjectSerializer.SamePath(full, _projectPath) ? _diskVersion : null;
        _diskVersion = ProjectSerializer.SaveVersion(full, file, expected);
        _projectPath = full;
        MarkSaved();
        StatusText.Text = "已保存：" + full;
    }

    private void OpenProjectFile(string path)
    {
        string full = Path.GetFullPath(path);
        var (file, version) = ProjectSerializer.ReadVersion(full);
        ReplaceProject(file, "已打开：" + Path.GetFileName(full), full, diskVersion: version);
    }

    private void OpenProject()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "打开工程",
            Filter = "RapidDraft 工程 (*.rdproj)|*.rdproj"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }
        try
        {
            OpenProjectFile(dialog.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show("打开失败：" + ex.Message, "RapidDraft",
                MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "打开失败";
        }
    }

    private void RefreshLayerCombo()
    {
        var selected=(LayerCombo.SelectedItem as ExportLayerInfo)?.Id;
        var layers=Canvas.ActiveLayers;
        if(ReferenceEquals(LayerCombo.ItemsSource,layers))return;
        LayerCombo.ItemsSource=layers;
        LayerCombo.SelectedItem=layers.FirstOrDefault(l=>l.Id==selected)??layers.FirstOrDefault();
    }

    private void LayerManager_Click(object sender,RoutedEventArgs e)
    {
        EnsureDrawing();
        var dialog=new LayerManagerDialog(Canvas.ActiveLayers,Canvas.Scene.LayerAssignments.Values){Owner=this};
        if(dialog.ShowDialog()==true&&Canvas.UpdateLayerDefinitions(dialog.Layers))StatusText.Text="已更新图层，随工程保存。";
    }

    private void GroupPaths_Click(object sender,RoutedEventArgs e)
    {
        bool ungroup=(string)((Button)sender).Tag=="ungroup";
        StatusText.Text=Canvas.GroupSelected(ungroup)?(ungroup?"已解组。":"已编组。"):"请选择轮廓。";
    }

    private void AssignLayerButton_Click(object sender, RoutedEventArgs e)
    {
        if (LayerCombo.SelectedItem is ExportLayerInfo layer)
        {
            Canvas.AssignLayerToSelection(layer.Id);
            StatusText.Text = $"已把选中轮廓分配到图层「{layer.Name}」。";
        }
    }

    /// <summary>连接 3ds Max 命名管道桥（由 --pipe 触发）。</summary>
    public async void ConnectBridge(string pipeName)
    {
        var client = new BridgeClient(pipeName);
        try
        {
            await client.ConnectAsync();
            _bridge = client;
            StatusText.Text = "已连接 3ds Max 桥。";
        }
        catch (Exception ex)
        {
            client.Dispose();
            StatusText.Text = "连接 3ds Max 失败：" + ex.Message;
        }
    }

    private string CollisionWarning() => Canvas.LastUnresolvedDimensions > 0
        ? $" 仍有 {Canvas.LastUnresolvedDimensions} 条未能自动避让。" : "";

    private void AvoidOverlap_Click(object sender, RoutedEventArgs e)
    {
        _dimensionStyle.AvoidTextOverlap = AvoidOverlapToggle.IsChecked == true;
        UpdateProjectTitle();
        _defaults.AvoidTextOverlap = _dimensionStyle.AvoidTextOverlap;
        try { AppConfiguration.WriteJson("dimension-style.json", _defaults); }
        catch (Exception ex) { MessageBox.Show("保存避让设置失败：" + ex.Message); }
        StatusText.Text = _dimensionStyle.AvoidTextOverlap ? "已开启新建/编辑标注自动避让。" : "已关闭自动避让。";
    }

    private void ArrangeDimensionText_Click(object sender, RoutedEventArgs e)
    {
        var result = Canvas.ArrangeDimensionText();
        StatusText.Text = $"已整理 {result.Moved} 条文字；{result.Unresolved} 条未能自动避让。";
    }

    private void MoveDimensionText_Click(object sender, RoutedEventArgs e)
    {
        if (Canvas.GetSelectedDimension() == null) { StatusText.Text = "请先选中一个尺寸标注。"; return; }
        SetTool(CanvasTool.Select);
        if (Canvas.BeginMoveDimensionText()) StatusText.Text = "移动文字：点击新的文字中心位置，Esc 取消。";
    }

    private void ResetDimensionTextPosition_Click(object sender, RoutedEventArgs e)
    {
        StatusText.Text = Canvas.ResetSelectedDimensionTextPosition() ? "已恢复默认文字位置。" : "请选择一条已移动文字的尺寸标注。";
    }

    private void DimensionText_Click(object sender, RoutedEventArgs e)
    {
        var dimension = Canvas.GetSelectedDimension();
        if (dimension == null)
        {
            StatusText.Text = "请先选中一个尺寸标注。";
            return;
        }
        EditDimensionText(dimension);
    }

    private void EditDimensionText(DimensionItem dimension)
    {
        var dialog = new TextInputDialog("编辑标注文字", dimension.UserText ?? "",
            "实测值：" + Canvas.GetMeasuredDimensionText(dimension) + "\n输入 <> 可保留实测值，例如：舞台宽度 <>；留空恢复自动数值。") { Owner = this };
        if (dialog.ShowDialog() == true && Canvas.SetDimensionText(dimension, dialog.Value))
            StatusText.Text = "已修改标注文字（测量值不变）。" + CollisionWarning();
    }

    private void DimensionStyle_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new DrawingStyleDialog(_dimensionStyle) { Owner=this };
        if(dialog.ShowDialog()!=true)return;
        _dimensionStyle=dialog.StyleValue;
        UpdateProjectTitle();
        Canvas.SetDimensionStyle(_dimensionStyle);
        AvoidOverlapToggle.IsChecked=_dimensionStyle.AvoidTextOverlap;
        if(dialog.ApplyTextHeight)Canvas.ResizeDimensions(_dimensionStyle.DefaultTextSize,false);
        if(_dimensionStyle.AvoidTextOverlap)Canvas.ArrangeDimensionText();
        try {AppConfiguration.WriteJson("dimension-style.json",_dimensionStyle); _defaults = _dimensionStyle.Copy();}
        catch(Exception ex){MessageBox.Show("保存默认样式失败："+ex.Message);}
        StatusText.Text="已更新当前图纸标注样式；保存工程可保留设置。";
    }

    private void DimensionTextSize_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new DimensionTextSizeDialog(_dimensionStyle.DefaultTextSize) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (dialog.Scope == 0)
        {
            _dimensionStyle.DefaultTextSize = dialog.TextSize;
            UpdateProjectTitle();
            Canvas.SetDimensionStyle(_dimensionStyle);
            _defaults.DefaultTextSize = dialog.TextSize;
            try { AppConfiguration.WriteJson("dimension-style.json", _defaults); }
            catch (Exception ex) { MessageBox.Show("字号已应用到本次运行，但保存设置失败：" + ex.Message); }
            StatusText.Text = $"新建标注默认字高：{dialog.TextSize:g} mm";
        }
        else
        {
            int count = Canvas.ResizeDimensions(dialog.TextSize, selectedOnly: dialog.Scope == 1);
            StatusText.Text = count > 0 ? $"已调整 {count} 条标注的字高。" + CollisionWarning() : "没有需要调整的标注。";
        }
    }

    private void AutoDimButton_Click(object sender, RoutedEventArgs e)
    {
        if (_document == null)
        {
            StatusText.Text = "没有内容，无法自动标注。";
            return;
        }
        var dialog = new AutoDimensionDialog(_dimensionStyle.DefaultTextSize, Canvas.SelectedIds.Count > 0) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        int count = Canvas.AutoDimensionContent(dialog.Options, dialog.SelectedOnly);
        StatusText.Text = count > 0 ? $"已生成 {count} 条自动标注（替换旧自动标注）。" + CollisionWarning() : "没有符合条件的尺寸，保留原有标注。";
    }

    private void GeometryCheckButton_Click(object sender, RoutedEventArgs e)
    {
        if (_document == null)
        {
            StatusText.Text = "没有内容，无法检查。";
            return;
        }
        var issues = GeometryChecker.Inspect(Canvas.EffectiveModel.Polylines);
        if (issues.Count == 0)
        {
            StatusText.Text = "几何检查：未发现问题。";
            return;
        }
        string text = string.Join("\n", issues.Select(i => $"[{i.Category}] {i.Description}"));
        MessageBox.Show($"发现 {issues.Count} 个问题：\n\n{text}", "几何检查",
            MessageBoxButton.OK, MessageBoxImage.Warning);
        StatusText.Text = $"几何检查：发现 {issues.Count} 个问题。";
    }

    private void AlignFeetButton_Click(object sender, RoutedEventArgs e)
    {
        if (Canvas.BeginDimensionFeetAlignment())
        {
            StatusText.Text = "排齐脚点：点击基准点（水平尺寸对齐到该点的 Y，垂直对齐到 X）。";
        }
        else
        {
            StatusText.Text = "请先选择线性尺寸。";
        }
    }

    private bool ConfirmGeometryReview()
    {
        var scene = Canvas.Scene;
        if (!scene.NeedsGeometryReview) return true;
        string items = $"尺寸 {scene.Dimensions.Count}，填充 {scene.Hatches.Count}，详图 {scene.DetailViews.Count}，" +
            $"文字 {scene.Texts.Count}，引线 {scene.Leaders.Count}";
        var choice = MessageBox.Show(this,
            "轮廓已更改或隐藏，请核对以下内容是否仍与图纸一致。\n" + items +
            "\n\n是：已复核，记入工程并继续。\n否：仅本次继续，下次仍提醒。\n取消：返回图纸。",
            "出图复核", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (choice == MessageBoxResult.Yes) Canvas.AcceptGeometryReview();
        return choice == MessageBoxResult.Yes || choice == MessageBoxResult.No;
    }

    private async void SendCorelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_document == null)
        {
            StatusText.Text = "没有内容，无法发送。";
            return;
        }
        if (!ConfirmGeometryReview()) return;
        var installations = CorelDrawDiscovery.FindInstalled();
        if (installations.Count == 0)
        {
            StatusText.Text = "未检测到 CorelDRAW（需安装并注册 COM）。";
            return;
        }
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "发送到 CorelDRAW",
            Filter = "CorelDRAW 文档 (*.cdr)|*.cdr",
            FileName = "drawing"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        string svg = Path.Combine(Path.GetTempPath(), "RapidDraft_" + Guid.NewGuid().ToString("N") + ".svg");
        try
        {
            var dto = await Canvas.CaptureExportAsync();
            await Task.Run(() => File.WriteAllText(svg, SvgRenderer.Render(dto)));
            await CorelDrawAutomation.SendAsync(svg, dialog.FileName, installations[0], closeAfterSend: true);
            StatusText.Text = $"已发送到 {installations[0].DisplayName}：{dialog.FileName}";
        }
        catch (Exception ex)
        {
            StatusText.Text = "发送失败：" + ex.Message;
        }
        finally
        {
            try { File.Delete(svg); }
            catch (Exception error) { System.Diagnostics.Trace.TraceWarning("清理临时 SVG 失败：" + error.Message); }
        }
    }

    private async void AppendButton_Click(object sender, RoutedEventArgs e)
    {
        if (_bridge == null)
        {
            StatusText.Text = "请在 Max 中重新选择对象，再点 3AD 宏，勾选“追加为独立视图”。";
            return;
        }
        try
        {
            string json = await _bridge.RequestAsync("APPEND");
            var doc = JsonSerializer.Deserialize<ContourDocument>(json, Json)
                ?? throw new InvalidDataException("返回内容为空。");
            // Bridge currently returns a complete projection, not a stable incremental delta.
            // Use the normal replacement confirmation so path IDs cannot retarget old edits.
            LoadDocument(doc, "3ds Max 桥返回的图纸");
        }
        catch (Exception ex)
        {
            StatusText.Text = "追加失败：" + ex.Message;
        }
    }

    private async void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_document == null)
        {
            StatusText.Text = "没有可导出的内容。";
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出",
            Filter = "SVG 矢量图 (*.svg)|*.svg|PDF 文档 (*.pdf)|*.pdf|DXF 图纸 (*.dxf)|*.dxf|DWG 图纸 (*.dwg)|*.dwg",
            FileName = "drawing"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        if (!ConfirmGeometryReview()) return;
        ExportButton.IsEnabled = false;
        try
        {
            var dto = await Canvas.CaptureExportAsync();
            string format = Path.GetExtension(dialog.FileName).TrimStart('.').ToLowerInvariant();
            string path = dialog.FileName;
            PdfExportOptions? options=null;
            if(format=="pdf")
            {
                var settings=new PdfExportDialog(dto){Owner=this};
                if(settings.ShowDialog()!=true)return;
                options=settings.Options;
            }
            StatusText.Text = "正在导出…";
            await Task.Run(() => ExportService.Export(dto, format, path,options));
            StatusText.Text = $"已导出：{dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show("导出失败：" + ex.Message, "RapidDraft",
                MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "导出失败";
        }
        finally
        {
            ExportButton.IsEnabled = true;
        }
    }
}
