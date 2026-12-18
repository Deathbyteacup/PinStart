// Fluent-style control templates for PinStart.exe. Colours come from DynamicResource brushes
// that MainWindow sets for light or dark mode, so the look follows the Windows theme live.

namespace PinStart
{
    static class Styles
    {
        public const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

  <Style x:Key='FocusRing'>
    <Setter Property='Control.Template'>
      <Setter.Value>
        <ControlTemplate>
          <Border Margin='-3' CornerRadius='7' BorderThickness='2' BorderBrush='{DynamicResource TextPrimary}' SnapsToDevicePixels='True'/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='StdButton' TargetType='Button'>
    <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
    <Setter Property='Background' Value='{DynamicResource ControlFill}'/>
    <Setter Property='BorderBrush' Value='{DynamicResource ControlStroke}'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='14,5,14,6'/>
    <Setter Property='MinHeight' Value='32'/>
    <Setter Property='MinWidth' Value='96'/>
    <Setter Property='FocusVisualStyle' Value='{DynamicResource FocusRing}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='bd' CornerRadius='4' Background='{TemplateBinding Background}'
                  BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' SnapsToDevicePixels='True'>
            <ContentPresenter x:Name='cp' Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='True'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{DynamicResource ControlFillHover}'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{DynamicResource ControlFillPressed}'/>
              <Setter TargetName='cp' Property='Opacity' Value='0.75'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter TargetName='bd' Property='Opacity' Value='0.45'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='AccentButton' TargetType='Button'>
    <Setter Property='Foreground' Value='{DynamicResource AccentText}'/>
    <Setter Property='Background' Value='{DynamicResource Accent}'/>
    <Setter Property='Padding' Value='14,5,14,6'/>
    <Setter Property='MinHeight' Value='32'/>
    <Setter Property='MinWidth' Value='96'/>
    <Setter Property='FocusVisualStyle' Value='{DynamicResource FocusRing}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='bd' CornerRadius='4' Background='{TemplateBinding Background}' SnapsToDevicePixels='True'>
            <ContentPresenter x:Name='cp' Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='True'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{DynamicResource AccentHover}'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{DynamicResource AccentPressed}'/>
              <Setter TargetName='cp' Property='Opacity' Value='0.8'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter TargetName='bd' Property='Opacity' Value='0.45'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='IconButton' TargetType='Button'>
    <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Width' Value='34'/>
    <Setter Property='Height' Value='32'/>
    <Setter Property='FontFamily' Value='Segoe Fluent Icons, Segoe MDL2 Assets'/>
    <Setter Property='FontSize' Value='14'/>
    <Setter Property='FocusVisualStyle' Value='{DynamicResource FocusRing}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='bd' CornerRadius='4' Background='{TemplateBinding Background}' SnapsToDevicePixels='True'>
            <ContentPresenter x:Name='cp' HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{DynamicResource SubtleHover}'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{DynamicResource SubtlePressed}'/>
              <Setter TargetName='cp' Property='Opacity' Value='0.7'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter TargetName='cp' Property='Opacity' Value='0.3'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='LinkButton' TargetType='Button'>
    <Setter Property='Foreground' Value='{DynamicResource LinkText}'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Padding' Value='8,4'/>
    <Setter Property='FocusVisualStyle' Value='{DynamicResource FocusRing}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='bd' CornerRadius='4' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
            <ContentPresenter x:Name='cp'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='bd' Property='Background' Value='{DynamicResource SubtleHover}'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='cp' Property='Opacity' Value='0.7'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style x:Key='Toggle' TargetType='CheckBox'>
    <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
    <Setter Property='FocusVisualStyle' Value='{DynamicResource FocusRing}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <Grid Background='Transparent'>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width='Auto'/>
              <ColumnDefinition Width='Auto'/>
            </Grid.ColumnDefinitions>
            <TextBlock x:Name='lbl' Text='Off' MinWidth='24' VerticalAlignment='Center' Margin='0,0,12,0' Foreground='{TemplateBinding Foreground}'/>
            <Border x:Name='track' Grid.Column='1' Width='40' Height='20' CornerRadius='10' BorderThickness='1'
                    BorderBrush='{DynamicResource ToggleOffStroke}' Background='{DynamicResource ToggleOffFill}' SnapsToDevicePixels='True'>
              <Ellipse x:Name='knob' Width='12' Height='12' HorizontalAlignment='Left' VerticalAlignment='Center' Margin='4,0,0,0'
                       Fill='{DynamicResource ToggleOffKnob}'/>
            </Border>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='track' Property='Background' Value='{DynamicResource ToggleOffFillHover}'/>
              <Setter TargetName='knob' Property='Width' Value='14'/>
              <Setter TargetName='knob' Property='Height' Value='14'/>
              <Setter TargetName='knob' Property='Margin' Value='3,0,0,0'/>
            </Trigger>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='lbl' Property='Text' Value='On'/>
              <Setter TargetName='track' Property='Background' Value='{DynamicResource Accent}'/>
              <Setter TargetName='track' Property='BorderBrush' Value='{DynamicResource Accent}'/>
              <Setter TargetName='knob' Property='Fill' Value='{DynamicResource AccentText}'/>
              <Setter TargetName='knob' Property='HorizontalAlignment' Value='Right'/>
              <Setter TargetName='knob' Property='Margin' Value='0,0,4,0'/>
            </Trigger>
            <MultiTrigger>
              <MultiTrigger.Conditions>
                <Condition Property='IsChecked' Value='True'/>
                <Condition Property='IsMouseOver' Value='True'/>
              </MultiTrigger.Conditions>
              <Setter TargetName='track' Property='Background' Value='{DynamicResource AccentHover}'/>
              <Setter TargetName='knob' Property='Margin' Value='0,0,3,0'/>
            </MultiTrigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.4'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ToolTip'>
    <Setter Property='Foreground' Value='{DynamicResource TextPrimary}'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToolTip'>
          <Border CornerRadius='4' Padding='9,6,9,7' BorderThickness='1'
                  Background='{DynamicResource ToolTipFill}' BorderBrush='{DynamicResource ToolTipStroke}'>
            <ContentPresenter/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='12'/>
    <Setter Property='MinWidth' Value='12'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent'>
            <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Border x:Name='t' Width='4' CornerRadius='2' HorizontalAlignment='Center' Background='{DynamicResource ScrollThumb}'/>
                      <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                          <Setter TargetName='t' Property='Width' Value='6'/>
                          <Setter TargetName='t' Property='CornerRadius' Value='3'/>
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

</ResourceDictionary>";
    }
}
