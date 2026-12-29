using UnityEngine;
namespace OrbitMenu;
public sealed partial class OrbitOverlay
{
    private Color customSurface;
    private float pickerHue,pickerSaturation,pickerValue;
    private int pickerTarget=-1;
    private void EditColor(int target)
    {
        pickerTarget=target;
        Color.RGBToHSV(target==0?Accent:customSurface,out pickerHue,out pickerSaturation,out pickerValue);
    }
    private float ColorPicker(float y)
    {
        if(pickerTarget<0)EditColor(0);
        if(ThirdButton(0,y,"Edit accent",pickerTarget==0))EditColor(0);
        if(ThirdButton(1,y,"Edit theme",pickerTarget==1))EditColor(1);
        y+=38;
        pickerHue=DenseSlider(y,"Hue","Color angle",pickerHue*360,0,360)/360;
        pickerSaturation=DenseSlider(y+68,"Saturation","Color intensity",pickerSaturation*100,0,100,"%")/100;
        pickerValue=DenseSlider(y+136,"Brightness","Color brightness",pickerValue*100,0,100,"%")/100;
        var color=Color.HSVToRGB(pickerHue,pickerSaturation,pickerValue);
        DrawSolidRect(new Rect(0,y+208,40,28),color);
        if(Button(48,y+208,contentWidth-48,"Apply color"))
        {
            var hex="#"+ColorUtility.ToHtmlStringRGB(color);
            if(pickerTarget==0){accentChoice=5;accentHex=accentInput=hex;}
            else {customSurface=color;themeChoice=3;Plugin.Instance.ThemeHex.Value=hex;}
            appliedTheme=-1;PersistFeaturePreferences(true);
        }
        return y+248;
    }
}
