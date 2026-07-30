Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Shapes
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq

Public Class MainWindow
    Inherits Window

    ' --- STRUCTURI PENTRU NOUL SISTEM DE LAYOUT ---
    Private Class LocalPosition
        Public Node As OrgChartNode
        Public X As Double
        Public Y As Double
    End Class

    Private Class DivisionLayout
        Public DivisionName As String
        Public Width As Double
        Public Height As Double
        Public Placements As New List(Of LocalPosition)
    End Class

    Private Class Connection
        Public Parent As EmployeeCard
        Public Child As EmployeeCard
        Public LineObj As Polyline
    End Class

    Private Class DivisionGroupContainer
        Public DivisionKey As String
        Public ContainerBorder As Border
        Public IncludedCards As New List(Of EmployeeCard)
    End Class

    Private activeConnections As New List(Of Connection)
    Private ToateCardurile As New List(Of EmployeeCard)
    Private SelectedCards As New List(Of EmployeeCard)
    Private DivisionContainers As New List(Of DivisionGroupContainer)

    Private ReadOnly configFilePath As String = IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "layout_config.txt")

    Public Sub New()
        InitializeComponent()
    End Sub

    ' --- 1. ZOOM ---
    Private Sub MainScroll_PreviewMouseWheel(sender As Object, e As MouseWheelEventArgs)
        If Keyboard.IsKeyDown(Key.LeftCtrl) OrElse Keyboard.IsKeyDown(Key.RightCtrl) Then
            e.Handled = True
            Dim zoomFactor As Double = 0.1
            If e.Delta > 0 Then
                CanvasScale.ScaleX += zoomFactor
                CanvasScale.ScaleY += zoomFactor
            Else
                If CanvasScale.ScaleX > 0.2 Then
                    CanvasScale.ScaleX -= zoomFactor
                    CanvasScale.ScaleY -= zoomFactor
                End If
            End If
        End If
    End Sub

    ' --- 2. ÎNCĂRCAREA ORGANIGRAMEI ---
    Private Sub BtnLoad_Click(sender As Object, e As RoutedEventArgs) Handles BtnLoad.Click
        OrgCanvas.Children.Clear()
        activeConnections.Clear()
        ToateCardurile.Clear()
        SelectedCards.Clear()
        DivisionContainers.Clear()

        CanvasScale.ScaleX = 1.0
        CanvasScale.ScaleY = 1.0

        Dim excelModule As New ExcelMockModule()
        Dim caleaCatreExcel = "C:\Users\carpp\Desktop\New Microsoft Excel Worksheet (2) (1).xlsx"
        Dim flatEmployees = excelModule.ExtractOrgChartData(caleaCatreExcel)

        ' Pasul A: Creăm arborele logic și filtrăm cu 0 și 1
        Dim roots = ConstruiesteArboreNoduri(flatEmployees)

        ' Pasul B: Colectăm absolut toți oamenii (și grupurile create) într-o singură listă
        Dim finalNodes As New List(Of OrgChartNode)
        For Each r In roots
            CollectAllNodes(r, finalNodes)
        Next

        ' Pasul C: Aici aplicăm IDEA TA! Calculăm cutiile de divizie separat.
        Dim layouts = GenerateDivisionLayouts(finalNodes)

        ' Pasul D: Așezăm cutiile și cardurile pe Canvas
        PackDivisionsAndDraw(layouts)

        ' Pasul E: Conectăm managerii de subalterni
        ConnectLines(finalNodes)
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

    Private Sub BtnExportPdf_Click(sender As Object, e As RoutedEventArgs) Handles BtnExportPdf.Click
        Dim printDlg As New PrintDialog()
        If printDlg.ShowDialog() = True Then
            Try
                CanvasScale.ScaleX = 1.0
                CanvasScale.ScaleY = 1.0
                Dim bounds = VisualTreeHelper.GetDescendantBounds(OrgCanvas)

                If bounds.IsEmpty OrElse bounds.Width <= 0 Then Return

                Dim dpi As Double = 300.0
                Dim targetWidth As Integer = CInt(bounds.Width * (dpi / 96.0))
                Dim targetHeight As Integer = CInt(bounds.Height * (dpi / 96.0))

                Dim renderBitmap As New Media.Imaging.RenderTargetBitmap(targetWidth, targetHeight, dpi, dpi, PixelFormats.Pbgra32)

                OrgCanvas.Measure(New Size(bounds.Width, bounds.Height))
                OrgCanvas.Arrange(New Rect(New Point(0, 0), bounds.Size))
                Dim transformGhicita As New TranslateTransform(-bounds.X, -bounds.Y)
                OrgCanvas.LayoutTransform = transformGhicita

                renderBitmap.Render(OrgCanvas)
                OrgCanvas.LayoutTransform = Nothing

                Dim imageControl As New Image() With {
                    .Source = renderBitmap,
                    .Width = printDlg.PrintableAreaWidth,
                    .Stretch = Stretch.Uniform
                }

                imageControl.Measure(New Size(printDlg.PrintableAreaWidth, printDlg.PrintableAreaHeight))
                imageControl.Arrange(New Rect(0, 0, printDlg.PrintableAreaWidth, printDlg.PrintableAreaHeight))

                printDlg.PrintVisual(imageControl, "Organigrama_AVAX_HD")
                MessageBox.Show("PDF-ul a fost generat la calitate înaltă!", "Succes", MessageBoxButton.OK, MessageBoxImage.Information)
            Catch ex As Exception
                MessageBox.Show("Eroare la export: " & ex.Message, "Eroare", MessageBoxButton.OK, MessageBoxImage.Error)
            End Try
        End If
    End Sub

    ' --- 3. LOGICA ARBORELUI (Neschimbată, funcționează perfect) ---
    Private Function ConstruiesteArboreNoduri(flatList As List(Of Employee)) As List(Of OrgChartNode)
        Dim dict As New Dictionary(Of Integer, OrgChartNode)
        Dim roots As New List(Of OrgChartNode)
        Dim assigned As New HashSet(Of Integer)

        For Each emp In flatList
            dict.Add(emp.EmployeeId, New OrgChartNode With {.EmployeeData = emp})
        Next

        For Each node In dict.Values
            Dim mId = node.EmployeeData.ManagerId
            If mId.HasValue AndAlso dict.ContainsKey(mId.Value) Then
                dict(mId.Value).Subordinates.Add(node)
                assigned.Add(node.EmployeeData.EmployeeId)
            End If
        Next

        Dim departamentManagers As New Dictionary(Of String, OrgChartNode)
        For Each node In dict.Values
            Dim emp = node.EmployeeData
            Dim rol = If(emp.RoleNameEN, "").ToUpper()
            Dim isManager = rol.Contains("MANAGER") OrElse rol.Contains("HEAD") OrElse rol.Contains("CHIEF") OrElse rol.Contains("SUPERVISOR") OrElse node.Subordinates.Count > 0

            Dim cheieDep = $"{emp.DivisionName}|{emp.DepartmentName}"
            If isManager AndAlso Not departamentManagers.ContainsKey(cheieDep) Then
                departamentManagers.Add(cheieDep, node)
            End If
        Next

        For Each node In dict.Values
            Dim emp = node.EmployeeData
            Dim rol = If(emp.RoleNameEN, "").ToUpper()

            If rol.Contains("SITE MANAGER") OrElse emp.ManagerId = -1 Then
                roots.Add(node)
                assigned.Add(emp.EmployeeId)
                Continue For
            End If

            If Not assigned.Contains(emp.EmployeeId) Then
                Dim cheieDep = $"{emp.DivisionName}|{emp.DepartmentName}"
                If departamentManagers.ContainsKey(cheieDep) AndAlso departamentManagers(cheieDep).EmployeeData.EmployeeId <> emp.EmployeeId Then
                    departamentManagers(cheieDep).Subordinates.Add(node)
                    assigned.Add(emp.EmployeeId)
                Else
                    roots.Add(node)
                    assigned.Add(emp.EmployeeId)
                End If
            End If
        Next

        For Each root In roots
            ProceseazaRegulaAfisare(root)
        Next

        Return roots
    End Function

    Private Sub ProceseazaRegulaAfisare(parentNode As OrgChartNode)
        Dim noduriDePastrat As New List(Of OrgChartNode)
        Dim grupuriAscunse As New Dictionary(Of String, Integer)

        Dim parentDiv = If(parentNode.EmployeeData IsNot Nothing, parentNode.EmployeeData.DivisionName, "CONSTRUCTION DIVISION")
        Dim parentDep = If(parentNode.EmployeeData IsNot Nothing, parentNode.EmployeeData.DepartmentName, "")

        For Each child In parentNode.Subordinates
            If child.EmployeeData IsNot Nothing AndAlso child.EmployeeData.ApareInOrganigrama = 0 Then
                Dim toateDatele = $"{child.EmployeeData.RoleNameEN} {child.EmployeeData.DepartmentName} {child.EmployeeData.FullName}".ToUpper()
                Dim titluGrup As String = "WORKERS"

                If toateDatele.Contains("CLEAN") Then
                    titluGrup = "CLEANING DEPT."
                ElseIf toateDatele.Contains("UNSKILLED") Then
                    titluGrup = "UNSKILLED WORKERS"
                ElseIf toateDatele.Contains("SKILLED") OrElse toateDatele.Contains("WELDER") OrElse toateDatele.Contains("PLUMBER") OrElse toateDatele.Contains("MECHANIC") Then
                    titluGrup = "SKILLED WORKERS"
                ElseIf Not String.IsNullOrEmpty(child.EmployeeData.DepartmentName) Then
                    titluGrup = child.EmployeeData.DepartmentName.ToUpper() & " WORKERS"
                End If

                If grupuriAscunse.ContainsKey(titluGrup) Then
                    grupuriAscunse(titluGrup) += 1
                Else
                    grupuriAscunse.Add(titluGrup, 1)
                End If
            Else
                ProceseazaRegulaAfisare(child)
                noduriDePastrat.Add(child)
            End If
        Next

        For Each kvp In grupuriAscunse
            Dim groupEmp As New Employee With {
                .DivisionName = parentDiv,
                .DepartmentName = parentDep,
                .RoleNameEN = kvp.Key,
                .EmployeeId = -999 ' ID Fictiv pentru grup
            }

            noduriDePastrat.Add(New OrgChartNode With {
                .IsGroup = True,
                .PeopleCount = kvp.Value,
                .GroupTitle = kvp.Key,
                .EmployeeData = groupEmp
            })
        Next

        parentNode.Subordinates = noduriDePastrat
    End Sub

    Private Sub CollectAllNodes(node As OrgChartNode, ByRef list As List(Of OrgChartNode))
        list.Add(node)
        For Each child In node.Subordinates
            CollectAllNodes(child, list)
        Next
    End Sub

    ' --- 4. SISTEMUL NOU: CALCULAREA SPAȚIULUI PENTRU FIECARE DIVIZIE ---
    ' --- 4. SISTEMUL NOU: CALCULAREA SPAȚIULUI PENTRU FIECARE DIVIZIE (CU WRAP INTERN) ---

    ' O funcție ajutătoare care ne spune dacă managerul are alți manageri sub el, sau doar angajați simpli
    Private Function HasLocalGrandchildren(node As OrgChartNode, allowedIds As HashSet(Of Integer)) As Boolean
        Dim subs = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
        For Each child In subs
            Dim grandSubs = child.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
            If grandSubs.Count > 0 Then Return True
        Next
        Return False
    End Function

    Private Function GenerateDivisionLayouts(allNodes As List(Of OrgChartNode)) As List(Of DivisionLayout)
        Dim groupedNodes = allNodes.GroupBy(Function(n) If(n.EmployeeData IsNot Nothing AndAlso Not String.IsNullOrEmpty(n.EmployeeData.DivisionName), n.EmployeeData.DivisionName, "FĂRĂ DIVIZIE")).ToList()
        Dim layouts As New List(Of DivisionLayout)

        For Each grp In groupedNodes
            Dim divLayout As New DivisionLayout With {.DivisionName = grp.Key}

            Dim divNodeIds As New HashSet(Of Integer)(grp.Select(Function(n) n.EmployeeData.EmployeeId))
            Dim localRoots As New List(Of OrgChartNode)

            For Each n In grp
                Dim pId = If(n.EmployeeData.ManagerId.HasValue, n.EmployeeData.ManagerId.Value, -1)
                If Not divNodeIds.Contains(pId) Then
                    localRoots.Add(n)
                End If
            Next

            Dim currentLocalX As Double = 30
            Dim maxLocalY As Double = 0
            Dim maxDivWidth As Double = 350

            Dim currentLineStartY As Double = 50
            Dim currentLineMaxBottom As Double = 50

            For Each root In localRoots
                Dim rootWidth = GetLocalTreeWidth(root, divNodeIds)

                ' Dacă avem mai multe ramuri într-o divizie (ex. 2 Site Manageri), și ele depășesc 1800px, coboară pe rândul următor în interiorul cutiei
                If currentLocalX + rootWidth > 1800 AndAlso currentLocalX > 30 Then
                    If currentLocalX > maxDivWidth Then maxDivWidth = currentLocalX
                    currentLocalX = 30
                    currentLineStartY = currentLineMaxBottom + 80
                    currentLineMaxBottom = currentLineStartY
                End If

                Dim bottomY = PlaceLocalTree(root, currentLocalX, currentLineStartY, divNodeIds, divLayout.Placements)

                If bottomY > currentLineMaxBottom Then currentLineMaxBottom = bottomY
                If bottomY > maxLocalY Then maxLocalY = bottomY

                currentLocalX += rootWidth + 40
            Next

            If currentLocalX > maxDivWidth Then maxDivWidth = currentLocalX

            divLayout.Width = maxDivWidth
            divLayout.Height = maxLocalY + 30
            layouts.Add(divLayout)
        Next

        Return layouts
    End Function

    Private Function GetLocalTreeWidth(node As OrgChartNode, allowedIds As HashSet(Of Integer)) As Double
        Dim subs = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
        Dim cardWidth As Double = 260
        Dim spacing As Double = 30

        If subs.Count = 0 Then Return cardWidth

        If HasLocalGrandchildren(node, allowedIds) Then
            Dim maxRowWidth As Double = 0
            Dim currentWidth As Double = 0
            Dim count = 0
            Dim limitaLatimeDepartament As Double = 1600 ' Când atinge lățimea asta, departamentele coboară pe rândul 2

            For Each s In subs
                Dim sWidth = GetLocalTreeWidth(s, allowedIds)

                If currentWidth + sWidth > limitaLatimeDepartament AndAlso count > 0 Then
                    If currentWidth > maxRowWidth Then maxRowWidth = currentWidth
                    currentWidth = 0
                    count = 0
                End If

                currentWidth += sWidth + spacing
                count += 1
            Next
            If currentWidth > maxRowWidth Then maxRowWidth = currentWidth

            Return Math.Max(cardWidth, maxRowWidth - spacing)
        Else
            ' Dacă sunt doar muncitori/specialiști, îi punem pe 2 coloane
            If subs.Count = 1 Then Return cardWidth
            Return 540 ' (260 lățime + 260 lățime + 20 spațiu)
        End If
    End Function

    Private Function PlaceLocalTree(node As OrgChartNode, startX As Double, y As Double, allowedIds As HashSet(Of Integer), ByRef placements As List(Of LocalPosition)) As Double
        Dim subs = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
        Dim treeWidth = GetLocalTreeWidth(node, allowedIds)

        ' Centrăm cardul șefului relativ la lățimea ramurii lui
        Dim cardX = startX + (treeWidth / 2) - 110 ' 110 = centrul fizic al unui EmployeeCard
        placements.Add(New LocalPosition With {.Node = node, .X = cardX, .Y = y})

        Dim maxBottom = y + 70
        Dim childY = y + 120

        If subs.Count = 0 Then Return maxBottom

        Dim spacing As Double = 30

        If HasLocalGrandchildren(node, allowedIds) Then
            ' --- AȘEZARE DEPARTAMENTE (CU WRAP LA LIMITĂ) ---
            Dim currentX = startX
            Dim currentLineStartY = childY
            Dim currentLineMaxBottom = childY
            Dim countOnLine = 0
            Dim limitaLatimeDepartament As Double = 1600

            For Each s In subs
                Dim sWidth = GetLocalTreeWidth(s, allowedIds)

                If currentX - startX + sWidth > limitaLatimeDepartament AndAlso countOnLine > 0 Then
                    currentX = startX
                    currentLineStartY = currentLineMaxBottom + 60
                    currentLineMaxBottom = currentLineStartY
                    countOnLine = 0
                End If

                Dim bottom = PlaceLocalTree(s, currentX, currentLineStartY, allowedIds, placements)
                If bottom > currentLineMaxBottom Then currentLineMaxBottom = bottom
                If bottom > maxBottom Then maxBottom = bottom

                currentX += sWidth + spacing
                countOnLine += 1
            Next
        Else
            ' --- AȘEZARE COMPACTĂ PE 2 COLOANE (PENTRU ANGAJAȚI SIMPLI) ---
            Dim nextY = childY
            Dim centerBase = startX + (treeWidth / 2)

            For i As Integer = 0 To subs.Count - 1
                Dim s = subs(i)
                Dim isLeft = (i Mod 2 = 0)

                Dim boxStartX As Double
                If subs.Count = 1 Then
                    boxStartX = centerBase - 130 ' Centrat perfect
                Else
                    boxStartX = If(isLeft, centerBase - 270, centerBase + 10) ' Stânga / Dreapta
                End If

                Dim bottom = PlaceLocalTree(s, boxStartX, nextY, allowedIds, placements)
                If bottom > maxBottom Then maxBottom = bottom

                If Not isLeft OrElse i = subs.Count - 1 Then
                    nextY = maxBottom + 20 ' Coborâm linia cu 20px după ce am completat cele 2 coloane
                End If
            Next
        End If

        Return maxBottom
    End Function

    ' --- 5. AȘEZAREA FIZICĂ A CUTIILOR (WRAP LAYOUT) ---
    Private Sub PackDivisionsAndDraw(layouts As List(Of DivisionLayout))
        Dim startX As Double = 100
        Dim startY As Double = 100
        Dim maxRowH As Double = 0

        Dim LIMITA_LATIME_RAND As Double = 3000 ' Când cutiile depășesc 3000 pixeli, trec dedesubt

        For Each div In layouts
            ' Dacă adăugarea diviziei depășește lățimea permisă, o mutăm pe un rând nou
            If startX + div.Width > LIMITA_LATIME_RAND AndAlso startX > 100 Then
                startX = 100
                startY += maxRowH + 100 ' 100px spațiu curat între rânduri
                maxRowH = 0
            End If

            ' 1. Desenăm Fundalul Cutiei de Divizie
            Dim border As New Border With {
                .BorderBrush = New SolidColorBrush(Colors.SteelBlue),
                .BorderThickness = New Thickness(2),
                .Background = New SolidColorBrush(Color.FromArgb(20, 70, 130, 180)),
                .CornerRadius = New CornerRadius(8),
                .Cursor = Cursors.SizeAll,
                .Width = div.Width,
                .Height = div.Height
            }

            Dim titlu As New TextBlock With {
                .Text = $"📁 DIVIZIA: {div.DivisionName.ToUpper()}",
                .FontWeight = FontWeights.Bold,
                .FontSize = 13,
                .Foreground = New SolidColorBrush(Colors.DarkSlateBlue),
                .Margin = New Thickness(15, 10, 0, 0)
            }
            border.Child = titlu

            Canvas.SetLeft(border, startX)
            Canvas.SetTop(border, startY)
            Panel.SetZIndex(border, -5)
            OrgCanvas.Children.Add(border)

            Dim divContainer As New DivisionGroupContainer With {
                .DivisionKey = div.DivisionName,
                .ContainerBorder = border
            }

            ' 2. Desenăm cardurile EXACT în interiorul cutiei
            For Each pos In div.Placements
                Dim card As New EmployeeCard()
                Dim idSef = If(pos.Node.EmployeeData.ManagerId.HasValue, pos.Node.EmployeeData.ManagerId.Value, 0)
                card.IncarcaDate(pos.Node, idSef)

                ' Le așezăm calculând coordonatele Cutiei + coordonatele locale
                Canvas.SetLeft(card, startX + pos.X)
                Canvas.SetTop(card, startY + pos.Y)

                OrgCanvas.Children.Add(card)
                divContainer.IncludedCards.Add(card)
                ToateCardurile.Add(card)

                AddHandler card.CardSelected, AddressOf OnCardSelected
                AddHandler card.CardMoved, AddressOf OnCardMoved
            Next

            ' Logica de drag pentru Divizie
            Dim isDraggingDiv As Boolean = False
            Dim lastMousePos As Point

            AddHandler border.MouseLeftButtonDown, Sub(sender As Object, e As MouseButtonEventArgs)
                                                       isDraggingDiv = True
                                                       lastMousePos = e.GetPosition(OrgCanvas)
                                                       border.CaptureMouse()
                                                       e.Handled = True
                                                   End Sub

            AddHandler border.MouseMove, Sub(sender As Object, e As MouseEventArgs)
                                             If isDraggingDiv Then
                                                 Dim currentPos = e.GetPosition(OrgCanvas)
                                                 Dim deltaX = currentPos.X - lastMousePos.X
                                                 Dim deltaY = currentPos.Y - lastMousePos.Y

                                                 Canvas.SetLeft(border, Canvas.GetLeft(border) + deltaX)
                                                 Canvas.SetTop(border, Canvas.GetTop(border) + deltaY)

                                                 For Each card In divContainer.IncludedCards
                                                     Canvas.SetLeft(card, Canvas.GetLeft(card) + deltaX)
                                                     Canvas.SetTop(card, Canvas.GetTop(card) + deltaY)
                                                 Next

                                                 UpdateLines()
                                                 lastMousePos = currentPos
                                             End If
                                         End Sub

            AddHandler border.MouseLeftButtonUp, Sub(sender As Object, e As MouseButtonEventArgs)
                                                     If isDraggingDiv Then
                                                         isDraggingDiv = False
                                                         border.ReleaseMouseCapture()
                                                     End If
                                                 End Sub

            DivisionContainers.Add(divContainer)

            startX += div.Width + 50 ' 50px spațiu între cutii pe orizontală
            If div.Height > maxRowH Then maxRowH = div.Height
        Next
    End Sub

    ' --- 6. DESENAREA LINIILOR (Fără să țină cont de granițele diviziilor) ---
    Private Sub ConnectLines(finalNodes As List(Of OrgChartNode))
        For Each childCard In ToateCardurile
            Dim childId = childCard.NodeData.EmployeeData.EmployeeId
            Dim managerId = childCard.NodeData.EmployeeData.ManagerId

            If managerId.HasValue AndAlso managerId.Value > 0 Then
                ' Căutăm cardul managerului
                Dim managerCard = ToateCardurile.FirstOrDefault(Function(c) Not c.NodeData.IsGroup AndAlso c.NodeData.EmployeeData.EmployeeId = managerId.Value)

                If managerCard IsNot Nothing Then
                    Dim legatura As New Polyline With {
                        .Stroke = New SolidColorBrush(Colors.Gray),
                        .StrokeThickness = 1.5,
                        .StrokeLineJoin = PenLineJoin.Round
                    }
                    Panel.SetZIndex(legatura, -2)
                    OrgCanvas.Children.Add(legatura)

                    activeConnections.Add(New Connection With {.Parent = managerCard, .Child = childCard, .LineObj = legatura})
                End If
            End If
        Next
        UpdateLines()
    End Sub

    Private Sub UpdateLines()
        For Each conn In activeConnections
            Dim pX = Canvas.GetLeft(conn.Parent) + 110
            Dim pY = Canvas.GetTop(conn.Parent) + 65
            Dim cX = Canvas.GetLeft(conn.Child) + 110
            Dim cY = Canvas.GetTop(conn.Child)

            conn.LineObj.Points.Clear()
            Dim cotituraY = cY - 15

            conn.LineObj.Points.Add(New Point(pX, pY))
            conn.LineObj.Points.Add(New Point(pX, cotituraY))
            conn.LineObj.Points.Add(New Point(cX, cotituraY))
            conn.LineObj.Points.Add(New Point(cX, cY))
        Next
    End Sub

    ' --- 7. MUTAREA INDIVIDUALĂ A CARDURILOR ---
    Private Sub OnCardSelected(sender As Object, isCtrlPressed As Boolean)
        Dim clickedCard As EmployeeCard = CType(sender, EmployeeCard)

        If Not isCtrlPressed Then
            If Not SelectedCards.Contains(clickedCard) Then
                For Each c In SelectedCards
                    c.IsSelected = False
                Next
                SelectedCards.Clear()
                clickedCard.IsSelected = True
                SelectedCards.Add(clickedCard)
            End If
        Else
            If SelectedCards.Contains(clickedCard) Then
                clickedCard.IsSelected = False
                SelectedCards.Remove(clickedCard)
            Else
                clickedCard.IsSelected = True
                SelectedCards.Add(clickedCard)
            End If
        End If
    End Sub

    Private Sub OnCardMoved(sender As Object, e As Point?)
        Dim activeCard As EmployeeCard = CType(sender, EmployeeCard)

        If e.HasValue Then
            Dim newPos As Point = e.Value
            Dim oldX = Canvas.GetLeft(activeCard)
            Dim oldY = Canvas.GetTop(activeCard)

            Dim deltaX = newPos.X - oldX
            Dim deltaY = newPos.Y - oldY

            If SelectedCards.Contains(activeCard) Then
                For Each card In SelectedCards
                    If card IsNot activeCard Then
                        Canvas.SetLeft(card, Canvas.GetLeft(card) + deltaX)
                        Canvas.SetTop(card, Canvas.GetTop(card) + deltaY)
                    End If
                Next
            End If

            Canvas.SetLeft(activeCard, newPos.X)
            Canvas.SetTop(activeCard, newPos.Y)
        End If

        UpdateLines()
    End Sub
End Class