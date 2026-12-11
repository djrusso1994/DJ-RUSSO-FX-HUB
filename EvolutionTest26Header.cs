using System;
using System.Windows;
namespace DJRussoFXHub;
public partial class MainWindow{
    private void ApplyUpdateHeader(string version){
        string name=HubBuildIdentity.UpdateName.Trim().ToUpperInvariant();
        int split=name.LastIndexOf(' ');
        UpdateTitleLine.Text=split>0?name[..split]:name;
        UpdateSubtitleLine.Text=split>0?name[(split+1)..]:"";
        UpdateSubtitleLine.Visibility=split>0?Visibility.Visible:Visibility.Collapsed;
        HubVersionText.Text="v"+version+(HubBuildIdentity.IsTest?" · "+HubBuildIdentity.Label:"");
    }
}
