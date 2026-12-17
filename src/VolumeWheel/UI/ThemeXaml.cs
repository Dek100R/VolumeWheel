namespace VolumeWheel.UI
{
    /// <summary>Стили интерфейса (разметка WPF, загружается при старте). Палитра: графит + шампанское золото.</summary>
    internal static class ThemeXaml
    {
        public const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

    <Color x:Key='CBg0'>#0D0E12</Color>
    <Color x:Key='CBg1'>#15171D</Color>
    <Color x:Key='CBg2'>#1C1F27</Color>
    <Color x:Key='CBg3'>#252935</Color>
    <Color x:Key='CStroke'>#262A34</Color>
    <Color x:Key='CText'>#F1F2F5</Color>
    <Color x:Key='CText2'>#A3A9B6</Color>
    <Color x:Key='CText3'>#6B7180</Color>
    <Color x:Key='CGold1'>#EED8A6</Color>
    <Color x:Key='CGold2'>#C9A465</Color>

    <SolidColorBrush x:Key='Bg0' Color='{StaticResource CBg0}'/>
    <SolidColorBrush x:Key='Bg1' Color='{StaticResource CBg1}'/>
    <SolidColorBrush x:Key='Bg2' Color='{StaticResource CBg2}'/>
    <SolidColorBrush x:Key='Bg3' Color='{StaticResource CBg3}'/>
    <SolidColorBrush x:Key='Stroke' Color='{StaticResource CStroke}'/>
    <SolidColorBrush x:Key='Text' Color='{StaticResource CText}'/>
    <SolidColorBrush x:Key='Text2' Color='{StaticResource CText2}'/>
    <SolidColorBrush x:Key='Text3' Color='{StaticResource CText3}'/>
    <SolidColorBrush x:Key='Gold' Color='{StaticResource CGold2}'/>
    <SolidColorBrush x:Key='GoldLight' Color='{StaticResource CGold1}'/>
    <SolidColorBrush x:Key='GoldTint' Color='#2B2519'/>
    <SolidColorBrush x:Key='Danger' Color='#E8707A'/>
    <SolidColorBrush x:Key='Ok' Color='#7BD3A0'/>

    <LinearGradientBrush x:Key='GoldGrad' StartPoint='0,0' EndPoint='1,1'>
        <GradientStop Color='#F1DDAE' Offset='0'/>
        <GradientStop Color='#C9A465' Offset='0.55'/>
        <GradientStop Color='#A9823F' Offset='1'/>
    </LinearGradientBrush>
    <LinearGradientBrush x:Key='WindowGrad' StartPoint='0,0' EndPoint='0,1'>
        <GradientStop Color='#17191F' Offset='0'/>
        <GradientStop Color='#0E0F13' Offset='1'/>
    </LinearGradientBrush>
    <LinearGradientBrush x:Key='CardGrad' StartPoint='0,0' EndPoint='0,1'>
        <GradientStop Color='#1C1F26' Offset='0'/>
        <GradientStop Color='#15171D' Offset='1'/>
    </LinearGradientBrush>

    <FontFamily x:Key='UiFont'>Segoe UI Variable Text, Segoe UI</FontFamily>
    <FontFamily x:Key='IconFont'>Segoe Fluent Icons, Segoe MDL2 Assets</FontFamily>

    <Style x:Key='Btn' TargetType='Button'>
        <Setter Property='Foreground' Value='{StaticResource Text}'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='BorderBrush' Value='#323745'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='16,8'/>
        <Setter Property='FontSize' Value='13'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg3}'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg2}'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter Property='Opacity' Value='0.45'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='BtnPrimary' TargetType='Button' BasedOn='{StaticResource Btn}'>
        <Setter Property='Foreground' Value='#17130B'/>
        <Setter Property='FontWeight' Value='SemiBold'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='b' Background='{StaticResource GoldGrad}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='b' Property='Opacity' Value='0.9'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='b' Property='Opacity' Value='0.78'/>
                        </Trigger>
                        <Trigger Property='IsEnabled' Value='False'>
                            <Setter TargetName='b' Property='Opacity' Value='0.4'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='IconBtn' TargetType='Button'>
        <Setter Property='Foreground' Value='{StaticResource Text2}'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='FontFamily' Value='{StaticResource IconFont}'/>
        <Setter Property='FontSize' Value='15'/>
        <Setter Property='Width' Value='34'/>
        <Setter Property='Height' Value='34'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='10'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg3}'/>
                            <Setter Property='Foreground' Value='{StaticResource Text}'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg2}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='CloseBtn' TargetType='Button' BasedOn='{StaticResource IconBtn}'>
        <Setter Property='FontSize' Value='11'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='b' Background='Transparent' CornerRadius='10'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='#C4424D'/>
                            <Setter Property='Foreground' Value='White'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='RowBtn' TargetType='Button'>
        <Setter Property='Foreground' Value='{StaticResource Text}'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Padding' Value='10,8'/>
        <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Button'>
                    <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='10' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg2}'/>
                        </Trigger>
                        <Trigger Property='IsPressed' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg3}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='Toggle' TargetType='CheckBox'>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='VerticalAlignment' Value='Center'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='CheckBox'>
                    <Grid Width='44' Height='24' Background='Transparent'>
                        <Border x:Name='track' CornerRadius='12' Background='{StaticResource Bg3}' BorderBrush='#3A3F4C' BorderThickness='1'/>
                        <Border x:Name='trackOn' CornerRadius='12' Background='{StaticResource GoldGrad}' Opacity='0'/>
                        <Ellipse x:Name='knob' Width='16' Height='16' HorizontalAlignment='Left' Margin='4,0,0,0' Fill='{StaticResource Text2}'>
                            <Ellipse.RenderTransform>
                                <TranslateTransform x:Name='tt' X='0'/>
                            </Ellipse.RenderTransform>
                        </Ellipse>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsChecked' Value='True'>
                            <Trigger.EnterActions>
                                <BeginStoryboard>
                                    <Storyboard>
                                        <DoubleAnimation Storyboard.TargetName='tt' Storyboard.TargetProperty='X' To='20' Duration='0:0:0.16'>
                                            <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>
                                        </DoubleAnimation>
                                        <DoubleAnimation Storyboard.TargetName='trackOn' Storyboard.TargetProperty='Opacity' To='1' Duration='0:0:0.16'/>
                                    </Storyboard>
                                </BeginStoryboard>
                            </Trigger.EnterActions>
                            <Trigger.ExitActions>
                                <BeginStoryboard>
                                    <Storyboard>
                                        <DoubleAnimation Storyboard.TargetName='tt' Storyboard.TargetProperty='X' To='0' Duration='0:0:0.16'>
                                            <DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>
                                        </DoubleAnimation>
                                        <DoubleAnimation Storyboard.TargetName='trackOn' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.16'/>
                                    </Storyboard>
                                </BeginStoryboard>
                            </Trigger.ExitActions>
                            <Setter TargetName='knob' Property='Fill' Value='#17130B'/>
                        </Trigger>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='track' Property='BorderBrush' Value='#4A5060'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='Segment' TargetType='RadioButton'>
        <Setter Property='Foreground' Value='{StaticResource Text2}'/>
        <Setter Property='FontSize' Value='12.5'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Margin' Value='0,0,6,6'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='RadioButton'>
                    <Border x:Name='b' CornerRadius='9' Padding='12,6' Background='{StaticResource Bg2}' BorderBrush='{StaticResource Stroke}' BorderThickness='1'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg3}'/>
                            <Setter Property='Foreground' Value='{StaticResource Text}'/>
                        </Trigger>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource GoldTint}'/>
                            <Setter TargetName='b' Property='BorderBrush' Value='#8C7246'/>
                            <Setter Property='Foreground' Value='{StaticResource GoldLight}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key='SliderFill' TargetType='RepeatButton'>
        <Setter Property='Focusable' Value='False'/>
        <Setter Property='IsTabStop' Value='False'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='RepeatButton'>
                    <Grid Background='Transparent'>
                        <Border Height='4' CornerRadius='2' Background='{StaticResource GoldGrad}'/>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style x:Key='SliderRest' TargetType='RepeatButton'>
        <Setter Property='Focusable' Value='False'/>
        <Setter Property='IsTabStop' Value='False'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='RepeatButton'>
                    <Grid Background='Transparent'>
                        <Border Height='4' CornerRadius='2' Background='{StaticResource Bg3}'/>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style x:Key='Slider' TargetType='Slider'>
        <Setter Property='Minimum' Value='0'/>
        <Setter Property='Maximum' Value='100'/>
        <Setter Property='IsMoveToPointEnabled' Value='True'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='VerticalAlignment' Value='Center'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='Slider'>
                    <Grid Height='24' Background='Transparent'>
                        <Track x:Name='PART_Track'>
                            <Track.DecreaseRepeatButton>
                                <RepeatButton Style='{StaticResource SliderFill}' Command='Slider.DecreaseLarge'/>
                            </Track.DecreaseRepeatButton>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton Style='{StaticResource SliderRest}' Command='Slider.IncreaseLarge'/>
                            </Track.IncreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType='Thumb'>
                                            <Grid Width='18' Height='18'>
                                                <Ellipse Fill='#40000000' Margin='-2'/>
                                                <Ellipse x:Name='e' Fill='#F7F2E6' Stroke='{StaticResource Gold}' StrokeThickness='2'/>
                                            </Grid>
                                            <ControlTemplate.Triggers>
                                                <Trigger Property='IsMouseOver' Value='True'>
                                                    <Setter TargetName='e' Property='Fill' Value='#FFFFFF'/>
                                                </Trigger>
                                            </ControlTemplate.Triggers>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ScrollBar'>
        <Setter Property='Width' Value='8'/>
        <Setter Property='MinWidth' Value='8'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='ScrollBar'>
                    <Track x:Name='PART_Track' IsDirectionReversed='True'>
                        <Track.Thumb>
                            <Thumb>
                                <Thumb.Template>
                                    <ControlTemplate TargetType='Thumb'>
                                        <Border x:Name='t' CornerRadius='3' Width='5' Background='#3A3F4C'/>
                                        <ControlTemplate.Triggers>
                                            <Trigger Property='IsMouseOver' Value='True'>
                                                <Setter TargetName='t' Property='Background' Value='#565C6B'/>
                                            </Trigger>
                                        </ControlTemplate.Triggers>
                                    </ControlTemplate>
                                </Thumb.Template>
                            </Thumb>
                        </Track.Thumb>
                    </Track>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType='ToolTip'>
        <Setter Property='Foreground' Value='{StaticResource Text}'/>
        <Setter Property='Background' Value='{StaticResource Bg2}'/>
        <Setter Property='BorderBrush' Value='{StaticResource Stroke}'/>
        <Setter Property='FontFamily' Value='{StaticResource UiFont}'/>
        <Setter Property='Padding' Value='10,6'/>
    </Style>

    <Style x:Key='NavItem' TargetType='RadioButton'>
        <Setter Property='Foreground' Value='{StaticResource Text2}'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Margin' Value='0,0,0,4'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='RadioButton'>
                    <Grid>
                        <Border x:Name='b' CornerRadius='10' Padding='12,9' Background='Transparent'>
                            <ContentPresenter VerticalAlignment='Center'/>
                        </Border>
                        <Border x:Name='bar' Width='3' Height='16' CornerRadius='2' HorizontalAlignment='Left' Background='{StaticResource GoldGrad}' Visibility='Collapsed'/>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg2}'/>
                            <Setter Property='Foreground' Value='{StaticResource Text}'/>
                        </Trigger>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='b' Property='Background' Value='{StaticResource Bg2}'/>
                            <Setter TargetName='bar' Property='Visibility' Value='Visible'/>
                            <Setter Property='Foreground' Value='{StaticResource GoldLight}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

</ResourceDictionary>";
    }
}
