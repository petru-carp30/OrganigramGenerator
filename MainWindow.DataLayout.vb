Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Threading
Imports OrganigramGenerator.DivisionRenderer

Partial Public Class MainWindow
Private Async Sub BtnLoad_Click(sender As Object, e As RoutedEventArgs) Handles BtnLoad.Click
    Dim caleaCatreExcel As String = "C:\Users\carpp\Desktop\people1.xlsx"

    _employeeRepository = New ExcelEmployeeRepository(caleaCatreExcel)
    Dim validationService As New HierarchyValidationService()
    Dim reassignService As New ReassignEmployeeService(_employeeRepository, validationService)

    _dragDropService = New DragDropService(reassignService)

    Dim employees = Await _employeeRepository.GetEmployeesAsync()
    Dim hierarchyErrors As List(Of String) = Nothing
    Dim hierarchyIsValid As Boolean = validationService.ValidateHierarchy(employees, hierarchyErrors)

    If Not hierarchyIsValid Then
        MessageBox.Show(String.Join(Environment.NewLine, hierarchyErrors), "Ierarhie invalidă", MessageBoxButton.OK, MessageBoxImage.Warning)
        Return
    End If

    FlatEmployeesList = New List(Of Employee)(employees)

    RedrawChart()
End Sub

' Actualizează metoda RedrawChart cu noul apel
Private Sub RedrawChart(Optional useSavedLayout As Boolean = True)
    OrgCanvas.Children.Clear()
    activeConnections.Clear()
    ToateCardurile.Clear()
    SelectedCards.Clear()
    DivisionContainers.Clear()

    CanvasScale.ScaleX = 1.0
    CanvasScale.ScaleY = 1.0
    MainScroll.ScrollToHorizontalOffset(0)
    MainScroll.ScrollToVerticalOffset(0)

    Dim roots = _dataOrgModule.ConstruiesteArboreNoduri(FlatEmployeesList)

    Dim finalNodes As New List(Of OrgChartNode)
    For Each r In roots
        CollectAllNodes(r, finalNodes)
    Next

    ' VERIFICĂM DACĂ EXISTĂ FIȘIERUL SALVAT
    If useSavedLayout AndAlso File.Exists(configFilePath) Then
        DeseneazaDinFisier(finalNodes)
    Else
        Dim layouts = _layoutEngine.GenerateDivisionLayouts(finalNodes)
        PackDivisionsAndDraw(layouts)
    End If
    ConnectLines(finalNodes)
    AttachDragFinishedHandlers()

    Dispatcher.BeginInvoke(New Action(
                           Sub()
                               UpdateCanvasBounds()
                               FitChartToWindow()
                           End Sub
    ), System.Windows.Threading.DispatcherPriority.ApplicationIdle)
End Sub

Private Sub DeseneazaDinFisier(finalNodes As List(Of OrgChartNode))
    ' 1. Citim coordonatele din fișierul text
    Dim coordonateSalvate As New Dictionary(Of String, Point)
    For Each linie In File.ReadAllLines(configFilePath)
        Dim parti = linie.Split(":"c)
        If parti.Length = 3 Then
            Dim id = parti(0)
            Dim x As Double
            Dim y As Double
            If Double.TryParse(parti(1), x) AndAlso Double.TryParse(parti(2), y) Then
                coordonateSalvate(id) = New Point(x, y)
            End If
        End If
    Next

    Dim defaultNewX As Double = 100
    Dim defaultNewY As Double = 100

    ' 2. Grupăm oamenii pe divizii
    Dim groupedNodes = finalNodes.GroupBy(Function(n) If(n.EmployeeData IsNot Nothing AndAlso Not String.IsNullOrEmpty(n.EmployeeData.DivisionName), n.EmployeeData.DivisionName, "FĂRĂ DIVIZIE")).ToList()

    For Each grp In groupedNodes
        Dim areOameniNoi As Boolean = False
        Dim minX_Salvat As Double = Double.MaxValue
        Dim minY_Salvat As Double = Double.MaxValue

        For Each node In grp
            Dim idSef = If(node.EmployeeData IsNot Nothing AndAlso node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, 0)
            Dim tempUniqueId = If(node.IsGroup, $"G_{idSef}_{node.GroupTitle.Replace(" ", "")}", $"E_{node.EmployeeData.EmployeeId}")

            If Not coordonateSalvate.ContainsKey(tempUniqueId) Then
                areOameniNoi = True
            Else
                Dim savedPos = coordonateSalvate(tempUniqueId)
                If savedPos.X < minX_Salvat Then minX_Salvat = savedPos.X
                If savedPos.Y < minY_Salvat Then minY_Salvat = savedPos.Y
            End If
        Next

        If areOameniNoi Then
            ' CAZUL 1: DIVIZIA ARE OAMENI NOI -> RECALCULARE MATEMATICĂ
            If minX_Salvat = Double.MaxValue Then
                minX_Salvat = defaultNewX
                minY_Salvat = defaultNewY
                defaultNewY += 300
            End If

            Dim noduriDivizie = grp.ToList()
            Dim layoutGenerat = _layoutEngine.GenerateDivisionLayouts(noduriDivizie)(0)
            _renderer.DrawSingleDivisionBox(layoutGenerat, minX_Salvat - 30, minY_Salvat - 50)
        Else
            ' CAZUL 2: DIVIZIA ESTE INTACTĂ -> FOLOSIM POZIȚIILE SALVATE

            Const cardWidth As Double = 220
            Const cardHeight As Double = 65
            Const sidePadding As Double = 30
            Const headerSpace As Double = 40
            Const bottomPadding As Double = 30

            Dim minCardX As Double = Double.MaxValue
            Dim minCardY As Double = Double.MaxValue
            Dim maxCardRight As Double = Double.MinValue
            Dim maxCardBottom As Double = Double.MinValue

            For Each node In grp
                Dim idSef = If(node.EmployeeData IsNot Nothing AndAlso node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, 0)
                Dim tempUniqueId = If(node.IsGroup, $"G_{idSef}_{node.GroupTitle.Replace(" ", "")}", $"E_{node.EmployeeData.EmployeeId}")
                Dim pozitie = coordonateSalvate(tempUniqueId)

                minCardX = Math.Min(minCardX, pozitie.X)
                minCardY = Math.Min(minCardY, pozitie.Y)
                maxCardRight = Math.Max(maxCardRight, pozitie.X + cardWidth)
                maxCardBottom = Math.Max(maxCardBottom, pozitie.Y + cardHeight)
            Next

            Dim boxX As Double = Math.Max(0, minCardX - sidePadding)
            Dim boxY As Double = Math.Max(0, minCardY - headerSpace)
            Dim savedPlacements As New List(Of LocalPosition)()

            For Each node In grp
                Dim idSef = If(node.EmployeeData IsNot Nothing AndAlso node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, 0)
                Dim tempUniqueId = If(node.IsGroup, $"G_{idSef}_{node.GroupTitle.Replace(" ", "")}", $"E_{node.EmployeeData.EmployeeId}")
                Dim pozitie = coordonateSalvate(tempUniqueId)

                savedPlacements.Add(New LocalPosition With {.Node = node, .X = pozitie.X - boxX, .Y = pozitie.Y - boxY})
            Next

            Dim divLayout As New DivisionLayout With {
                .DivisionName = grp.Key,
                .Width = Math.Max(350, maxCardRight - boxX + sidePadding),
                .Height = Math.Max(120, maxCardBottom - boxY + bottomPadding),
                .Placements = savedPlacements
            }

            _renderer.DrawSingleDivisionBox(divLayout, boxX, boxY)
        End If
    Next
End Sub

Private Sub BtnSave_Click(sender As Object, e As RoutedEventArgs) Handles BtnSave.Click
    Dim liniiSalvate As New List(Of String)
    For Each card In ToateCardurile
        Dim x = Canvas.GetLeft(card)
        Dim y = Canvas.GetTop(card)
        liniiSalvate.Add($"{card.UniqueId}:{x}:{y}")
    Next
    File.WriteAllLines(configFilePath, liniiSalvate)
    MessageBox.Show("Layout-ul custom a fost salvat cu succes pe Desktop (layout_config.txt)!", "Succes")
End Sub

Private Sub CollectAllNodes(node As OrgChartNode, ByRef list As List(Of OrgChartNode))
    list.Add(node)
    For Each child In node.Subordinates
        CollectAllNodes(child, list)
    Next
End Sub

Private Function DrawCenteredDivisionRow(rowLayouts As List(Of DivisionLayout), currentY As Double, contentWidth As Double, pageMargin As Double, horizontalGap As Double, verticalGap As Double) As Double
    If rowLayouts Is Nothing OrElse rowLayouts.Count = 0 Then Return currentY

    Dim rowWidth As Double = rowLayouts.Sum(Function(layout) layout.Width) + (rowLayouts.Count - 1) * horizontalGap
    Dim currentX As Double = pageMargin + Math.Max(0, (contentWidth - rowWidth) / 2)
    Dim maxRowHeight As Double = 0

    For Each layout In rowLayouts
        _renderer.DrawSingleDivisionBox(layout, currentX, currentY)
        If layout.Height > maxRowHeight Then maxRowHeight = layout.Height
        currentX += layout.Width + horizontalGap
    Next

    Return currentY + maxRowHeight + verticalGap
End Function

Public Sub PackDivisionsAndDraw(layouts As List(Of DivisionLayout))
    If layouts Is Nothing OrElse layouts.Count = 0 Then Return

    Const A3LandscapeWidth As Double = 1587
    Const A3LandscapeHeight As Double = 1123
    Const PageMargin As Double = 50
    Const HorizontalGap As Double = 40
    Const VerticalGap As Double = 40

    Dim contentWidth As Double = A3LandscapeWidth - 2 * PageMargin
    Dim siteLayout = layouts.FirstOrDefault(Function(layout) layout.DivisionName.ToUpper().Contains("SITE MANAGEMENT"))
    Dim remainingLayouts = layouts.Where(Function(layout) layout IsNot siteLayout).ToList()

    ' Divizia mare de la bază va fi pusă sub SITE MANAGEMENT.
    Dim largeLayout = remainingLayouts.OrderByDescending(Function(layout) layout.Width).FirstOrDefault()

    If largeLayout IsNot Nothing Then
        remainingLayouts.Remove(largeLayout)
    End If

    ' Coloana din stânga conține diviziile mari.
    Dim leftLayouts As New List(Of DivisionLayout)()

    If siteLayout IsNot Nothing Then leftLayouts.Add(siteLayout)
    If largeLayout IsNot Nothing Then leftLayouts.Add(largeLayout)

    ' Diviziile mici vor fi puse în coloana din dreapta.
    Dim rightLayouts = remainingLayouts.OrderByDescending(Function(layout) layout.Height).ToList()

    Dim leftWidth As Double = If(leftLayouts.Count > 0, leftLayouts.Max(Function(layout) layout.Width), 0)
    Dim rightWidth As Double = If(rightLayouts.Count > 0, rightLayouts.Max(Function(layout) layout.Width), 0)
    Dim requiredWidth As Double = leftWidth

    If rightLayouts.Count > 0 Then requiredWidth += HorizontalGap + rightWidth

    If requiredWidth <= contentWidth Then
        Dim leftX As Double = PageMargin + (contentWidth - requiredWidth) / 2
        Dim rightX As Double = leftX + leftWidth + HorizontalGap
        Dim leftY As Double = PageMargin
        Dim rightY As Double = PageMargin

        For Each layout In leftLayouts
            Dim boxX As Double = leftX + (leftWidth - layout.Width) / 2
            _renderer.DrawSingleDivisionBox(layout, boxX, leftY)
            leftY += layout.Height + VerticalGap
        Next

        For Each layout In rightLayouts
            Dim boxX As Double = rightX + (rightWidth - layout.Width) / 2
            _renderer.DrawSingleDivisionBox(layout, boxX, rightY)
            rightY += layout.Height + VerticalGap
        Next

        Dim contentBottom As Double = Math.Max(leftY, rightY) - VerticalGap + PageMargin
        OrgCanvas.Width = A3LandscapeWidth
        OrgCanvas.Height = Math.Max(A3LandscapeHeight, contentBottom)
        Return
    End If

    ' Rezervă: dacă cele două coloane nu încap, folosim rânduri.
    Dim orderedLayouts As New List(Of DivisionLayout)()

    If siteLayout IsNot Nothing Then orderedLayouts.Add(siteLayout)

    orderedLayouts.AddRange(layouts.Where(Function(layout) layout IsNot siteLayout).OrderByDescending(Function(layout) layout.Width))

    Dim currentRow As New List(Of DivisionLayout)()
    Dim currentRowWidth As Double = 0
    Dim currentY As Double = PageMargin

    For Each layout In orderedLayouts
        Dim widthWithGap As Double = layout.Width

        If currentRow.Count > 0 Then widthWithGap += currentRowWidth + HorizontalGap

        If currentRow.Count > 0 AndAlso widthWithGap > contentWidth Then
            currentY = DrawCenteredDivisionRow(currentRow, currentY, contentWidth, PageMargin, HorizontalGap, VerticalGap)
            currentRow = New List(Of DivisionLayout)()
            currentRowWidth = 0
        End If

        If currentRow.Count > 0 Then currentRowWidth += HorizontalGap

        currentRow.Add(layout)
        currentRowWidth += layout.Width
    Next

    If currentRow.Count > 0 Then
        currentY = DrawCenteredDivisionRow(currentRow, currentY, contentWidth, PageMargin, HorizontalGap, VerticalGap)
    End If

    OrgCanvas.Width = A3LandscapeWidth
    OrgCanvas.Height = Math.Max(A3LandscapeHeight, currentY)
End Sub
End Class
