Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input

Partial Public Class MainWindow
Private Sub MainScroll_PreviewMouseWheel(sender As Object, e As MouseWheelEventArgs)
    If Keyboard.IsKeyDown(Key.LeftCtrl) OrElse Keyboard.IsKeyDown(Key.RightCtrl) Then
        Dim oldScale As Double = CanvasScale.ScaleX
        Dim newScale As Double

        If e.Delta > 0 Then
            newScale = oldScale + 0.1
        Else
            newScale = oldScale - 0.1
        End If

        newScale = Math.Max(0.1, Math.Min(newScale, 3.0))

        Dim mousePosition As Point = e.GetPosition(MainScroll)
        Dim contentX As Double = (MainScroll.HorizontalOffset + mousePosition.X) / oldScale
        Dim contentY As Double = (MainScroll.VerticalOffset + mousePosition.Y) / oldScale

        CanvasScale.ScaleX = newScale
        CanvasScale.ScaleY = newScale

        ZoomContainer.UpdateLayout()
        MainScroll.UpdateLayout()

        MainScroll.ScrollToHorizontalOffset(contentX * newScale - mousePosition.X)
        MainScroll.ScrollToVerticalOffset(contentY * newScale - mousePosition.Y)

        e.Handled = True
    Else
        MainScroll.ScrollToVerticalOffset(MainScroll.VerticalOffset - e.Delta)
        e.Handled = True
    End If
End Sub

Private Sub FitChartToWindow()
    If OrgCanvas.Width <= 0 OrElse OrgCanvas.Height <= 0 Then Return
    If MainScroll.ViewportWidth <= 0 OrElse MainScroll.ViewportHeight <= 0 Then Return

    Dim availableWidth As Double = Math.Max(1, MainScroll.ViewportWidth - 40)
    Dim availableHeight As Double = Math.Max(1, MainScroll.ViewportHeight - 40)

    Dim scaleX As Double = availableWidth / OrgCanvas.Width
    Dim scaleY As Double = availableHeight / OrgCanvas.Height
    Dim newScale As Double = Math.Min(scaleX, scaleY)

    newScale = Math.Min(newScale, 1.0)
    newScale = Math.Max(newScale, 0.1)

    CanvasScale.ScaleX = newScale
    CanvasScale.ScaleY = newScale

    ZoomContainer.UpdateLayout()
    MainScroll.UpdateLayout()

    MainScroll.ScrollToHorizontalOffset(0)
    MainScroll.ScrollToVerticalOffset(0)
End Sub

Private Sub BtnFitChart_Click(sender As Object, e As RoutedEventArgs)
    FitChartToWindow()
End Sub

Private Sub UpdateCanvasBounds()
    Dim maxRight As Double = 1587
    Dim maxBottom As Double = 1123

    For Each element As UIElement In OrgCanvas.Children
        Dim left As Double = Canvas.GetLeft(element)
        Dim top As Double = Canvas.GetTop(element)

        If Double.IsNaN(left) Then left = 0
        If Double.IsNaN(top) Then top = 0

        Dim elementWidth As Double = element.RenderSize.Width
        Dim elementHeight As Double = element.RenderSize.Height

        Dim frameworkElement = TryCast(element, FrameworkElement)

        If frameworkElement IsNot Nothing Then
            If frameworkElement.ActualWidth > 0 Then elementWidth = frameworkElement.ActualWidth
            If frameworkElement.ActualHeight > 0 Then elementHeight = frameworkElement.ActualHeight
            If elementWidth <= 0 AndAlso Not Double.IsNaN(frameworkElement.Width) Then elementWidth = frameworkElement.Width
            If elementHeight <= 0 AndAlso Not Double.IsNaN(frameworkElement.Height) Then elementHeight = frameworkElement.Height
        End If

        maxRight = Math.Max(maxRight, left + elementWidth)
        maxBottom = Math.Max(maxBottom, top + elementHeight)
    Next

    OrgCanvas.Width = maxRight + 100
    OrgCanvas.Height = maxBottom + 100

    OrgCanvas.UpdateLayout()
    ZoomContainer.UpdateLayout()
    MainScroll.UpdateLayout()
End Sub
End Class
