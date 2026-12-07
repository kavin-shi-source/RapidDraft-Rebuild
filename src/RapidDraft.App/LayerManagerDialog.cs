using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using RapidDraft.Core.Export;

namespace RapidDraft.App;

internal sealed class LayerManagerDialog:Window
{
    public IReadOnlyList<ExportLayerInfo> Layers {get;private set;}=Array.Empty<ExportLayerInfo>();

    public LayerManagerDialog(IReadOnlyList<ExportLayerInfo> source,IEnumerable<string> assigned)
    {
        Title="图层管理";Width=760;Height=430;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var panel=new DockPanel{Margin=new Thickness(12)};
        var items=new ObservableCollection<ExportLayerInfo>(source.Select(l=>l.Clone()));
        var used=assigned.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var table=new DataGrid{ItemsSource=items,AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,SelectionMode=DataGridSelectionMode.Single};
        void TextColumn(string label,string property,double width)
        { table.Columns.Add(new DataGridTextColumn{Header=label,Binding=new Binding(property){ValidatesOnExceptions=true},Width=width}); }
        void CheckColumn(string label,string property)
        { table.Columns.Add(new DataGridCheckBoxColumn{Header=label,Binding=new Binding(property),Width=70}); }
        TextColumn("名称","Name",140);TextColumn("线宽 mm","WidthScale",75);TextColumn("颜色 #RRGGBB","ColorHex",120);
        CheckColumn("虚线","Dashed");CheckColumn("显示","Visible");CheckColumn("锁定","Locked");TextColumn("淡显 %","Fade",75);
        var commands=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
        var add=new Button{Content="新增图层",Padding=new Thickness(8,4,8,4)};
        add.Click+=(_,_)=>{var id=Guid.NewGuid().ToString("N");items.Add(new ExportLayerInfo{Id=id,Name="图层-"+id[..4]});table.SelectedItem=items[^1];};
        var delete=new Button{Content="删除未使用图层",Margin=new Thickness(8,0,0,0)};
        delete.Click+=(_,_)=>{if(table.SelectedItem is ExportLayerInfo layer&&items.Count>1&&!used.Contains(layer.Id))items.Remove(layer);else MessageBox.Show(this,"图层正在使用或至少需保留一层。",Title);};
        commands.Children.Add(add);commands.Children.Add(delete);
        DockPanel.SetDock(commands,Dock.Top);panel.Children.Add(commands);
        var bottom=new StackPanel{Margin=new Thickness(0,8,0,0)};
        bottom.Children.Add(new TextBlock{Text="颜色留空为黑/白自动色；隐藏图层不显示、不导出；锁定图层不可编辑，但仍可捕捉。淡显适用于画布与 PDF/SVG。",TextWrapping=TextWrapping.Wrap});
        DimensionDialogFields.Buttons(bottom,this,()=>
        {
            if(!table.CommitEdit(DataGridEditingUnit.Cell,true)||!table.CommitEdit(DataGridEditingUnit.Row,true)||!LayerLibrary.Valid(items.ToList()))
            { MessageBox.Show(this,"请检查图层名称、颜色、线宽、淡显范围和重复名称。",Title);return false; }
            Layers=items.Select(l=>l.Clone()).ToList();return true;
        });
        DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);panel.Children.Add(table);Content=panel;
    }
}
