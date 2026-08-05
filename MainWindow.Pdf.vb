Imports System.Collections.Generic
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Media.Effects

Partial Public Class MainWindow

    Private Sub BtnExportPdf_Click(sender As Object, e As RoutedEventArgs) Handles BtnExportPdf.Click
        If OrgCanvas.Children.Count = 0 Then
            MessageBox.Show("Încarcă mai întâi organigrama.", "Organigramă goală", MessageBoxButton.OK, MessageBoxImage.Warning)
            Return
        End If

        Dim printDialog As New PrintDialog()

        If printDialog.ShowDialog() <> True Then Return

        Dim savedEffects As Dictionary(Of UIElement, Effect) = DisableVisualEffects(OrgCanvas)
        Dim oldFormattingMode As TextFormattingMode = TextOptions.GetTextFormattingMode(OrgCanvas)

        Try
            TextOptions.SetTextFormattingMode(OrgCanvas, TextFormattingMode.Ideal)
            OrgCanvas.UpdateLayout()

            Dim bounds As Rect = GetChartContentBounds()

            If bounds.IsEmpty OrElse bounds.Width <= 0 OrElse bounds.Height <= 0 Then
                Throw New InvalidOperationException("Nu există elemente vizibile pentru export.")
            End If

            Const margin As Double = 20

            Dim availableWidth As Double = Math.Max(1, printDialog.PrintableAreaWidth - margin * 2)
            Dim availableHeight As Double = Math.Max(1, printDialog.PrintableAreaHeight - margin * 2)
            Dim scale As Double = Math.Min(availableWidth / bounds.Width, availableHeight / bounds.Height)

            Dim printWidth As Double = bounds.Width * scale
            Dim printHeight As Double = bounds.Height * scale
            Dim printX As Double = (printDialog.PrintableAreaWidth - printWidth) / 2
            Dim printY As Double = (printDialog.PrintableAreaHeight - printHeight) / 2

            Dim printVisual As New DrawingVisual()

            Using context As DrawingContext = printVisual.RenderOpen()
                context.DrawRectangle(Brushes.White, Nothing, New Rect(0, 0, printDialog.PrintableAreaWidth, printDialog.PrintableAreaHeight))

                Dim chartBrush As New VisualBrush(OrgCanvas) With {
                    .Viewbox = bounds,
                    .ViewboxUnits = BrushMappingMode.Absolute,
                    .Stretch = Stretch.Fill
                }

                context.DrawRectangle(chartBrush, Nothing, New Rect(printX, printY, printWidth, printHeight))
            End Using

            printDialog.PrintVisual(printVisual, "Organigrama AVAX")
        Catch ex As Exception
            MessageBox.Show("PDF-ul nu a putut fi generat:" & Environment.NewLine & ex.Message, "Eroare la export", MessageBoxButton.OK, MessageBoxImage.Error)
        Finally
            RestoreVisualEffects(savedEffects)
            TextOptions.SetTextFormattingMode(OrgCanvas, oldFormattingMode)
        End Try
    End Sub

    Private Function GetChartContentBounds() As Rect
        Dim result As Rect = Rect.Empty

        For Each element As UIElement In OrgCanvas.Children
            element.UpdateLayout()

            Dim elementBounds As Rect = VisualTreeHelper.GetDescendantBounds(element)
            Dim frameworkElement As FrameworkElement = TryCast(element, FrameworkElement)

            If elementBounds.IsEmpty AndAlso frameworkElement IsNot Nothing Then
                elementBounds = New Rect(0, 0, frameworkElement.ActualWidth, frameworkElement.ActualHeight)
            End If

            If elementBounds.IsEmpty Then Continue For

            Dim transform As GeneralTransform = element.TransformToAncestor(OrgCanvas)
            Dim transformedBounds As Rect = transform.TransformBounds(elementBounds)

            If result.IsEmpty Then
                result = transformedBounds
            Else
                result.Union(transformedBounds)
            End If
        Next

        If Not result.IsEmpty Then result.Inflate(20, 20)

        Return result
    End Function

    Private Function DisableVisualEffects(root As DependencyObject) As Dictionary(Of UIElement, Effect)
        Dim savedEffects As New Dictionary(Of UIElement, Effect)
        DisableVisualEffectsRecursive(root, savedEffects)
        Return savedEffects
    End Function

    Private Sub DisableVisualEffectsRecursive(element As DependencyObject, savedEffects As Dictionary(Of UIElement, Effect))
        Dim uiElement As UIElement = TryCast(element, UIElement)

        If uiElement IsNot Nothing AndAlso uiElement.Effect IsNot Nothing Then
            savedEffects(uiElement) = uiElement.Effect
            uiElement.Effect = Nothing
        End If

        For index As Integer = 0 To VisualTreeHelper.GetChildrenCount(element) - 1
            DisableVisualEffectsRecursive(VisualTreeHelper.GetChild(element, index), savedEffects)
        Next
    End Sub

    Private Sub RestoreVisualEffects(savedEffects As Dictionary(Of UIElement, Effect))
        For Each item In savedEffects
            item.Key.Effect = item.Value
        Next
    End Sub

End Class