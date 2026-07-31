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
    Public Shared IsEditMode As Boolean = False
    Private FlatEmployeesList As New List(Of Employee) ' Memoria aplicației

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
        Dim excelModule As New ExcelMockModule()
        Dim caleaCatreExcel = "C:\Users\carpp\Desktop\people.xlsx"

        Dim caleaLayoutConfig = configFilePath

        ' 1. Citim și salvăm în memoria globală o singură dată
        FlatEmployeesList = excelModule.ExtractOrgChartData(caleaCatreExcel)

        ' 2. Desenăm
        RedrawChart()
    End Sub

    Private Sub RedrawChart()
        OrgCanvas.Children.Clear()
        activeConnections.Clear()
        ToateCardurile.Clear()
        SelectedCards.Clear()
        DivisionContainers.Clear()

        CanvasScale.ScaleX = 1.0
        CanvasScale.ScaleY = 1.0

        Dim roots = ConstruiesteArboreNoduri(FlatEmployeesList)
        Dim finalNodes As New List(Of OrgChartNode)
        For Each r In roots
            CollectAllNodes(r, finalNodes)
        Next

        ' VERIFICĂM DACĂ EXISTĂ FIȘIERUL SALVAT
        If File.Exists(configFilePath) Then
            DeseneazaDinFisier(finalNodes)
        Else
            Dim layouts = GenerateDivisionLayouts(finalNodes)
            PackDivisionsAndDraw(layouts)
        End If

        ConnectLines(finalNodes)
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
            Dim divContainer As New DivisionGroupContainer With {.DivisionKey = grp.Key}

            ' Aflăm dacă această divizie are oameni noi și unde era poziționată pe ecran
            Dim areOameniNoi As Boolean = False
            Dim minX_Salvat As Double = Double.MaxValue
            Dim minY_Salvat As Double = Double.MaxValue

            For Each node In grp
                Dim idSef = If(node.EmployeeData IsNot Nothing AndAlso node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, 0)
                Dim tempUniqueId = If(node.IsGroup, $"G_{idSef}_{node.GroupTitle.Replace(" ", "")}", $"E_{node.EmployeeData.EmployeeId}")

                If Not coordonateSalvate.ContainsKey(tempUniqueId) Then
                    areOameniNoi = True ' Am depistat un om nou! Trebuie să restructurăm divizia.
                Else
                    ' Salvăm colțul stânga-sus al diviziei pentru a ști unde să o punem la loc după restructurare
                    Dim savedPos = coordonateSalvate(tempUniqueId)
                    If savedPos.X < minX_Salvat Then minX_Salvat = savedPos.X
                    If savedPos.Y < minY_Salvat Then minY_Salvat = savedPos.Y
                End If
            Next

            ' Variabile pentru desenarea finală a cutiei diviziei
            Dim minX As Double = Double.MaxValue
            Dim minY As Double = Double.MaxValue
            Dim maxX As Double = Double.MinValue
            Dim maxY As Double = Double.MinValue

            If areOameniNoi Then
                ' =========================================================
                ' CAZUL 1: DIVIZIA ARE OAMENI NOI -> RECALCULARE MATEMATICĂ
                ' =========================================================

                ' Dacă e o divizie cu totul nouă, o punem pe ecran jos
                If minX_Salvat = Double.MaxValue Then
                    minX_Salvat = defaultNewX
                    minY_Salvat = defaultNewY
                    defaultNewY += 300
                End If

                ' Generăm matematic layout-ul doar pentru această divizie
                Dim noduriDivizie = grp.ToList()
                Dim layoutGenerat = GenerateDivisionLayouts(noduriDivizie)(0) ' Va returna un singur layout

                For Each pos In layoutGenerat.Placements
                    Dim card As New EmployeeCard()
                    Dim idSef = If(pos.Node.EmployeeData IsNot Nothing AndAlso pos.Node.EmployeeData.ManagerId.HasValue, pos.Node.EmployeeData.ManagerId.Value, 0)
                    card.IncarcaDate(pos.Node, idSef)

                    ' Plasăm cardul folosind coordonata de bază a diviziei + aranjamentul perfect calculat
                    Dim finalX = minX_Salvat + pos.X - 30 ' -30 ca să anulăm padding-ul standard din funcție
                    Dim finalY = minY_Salvat + pos.Y - 50

                    Canvas.SetLeft(card, finalX)
                    Canvas.SetTop(card, finalY)

                    If finalX < minX Then minX = finalX
                    If finalY < minY Then minY = finalY
                    If finalX + 220 > maxX Then maxX = finalX + 260
                    If finalY + 65 > maxY Then maxY = finalY + 100

                    OrgCanvas.Children.Add(card)
                    divContainer.IncludedCards.Add(card)
                    ToateCardurile.Add(card)

                    AddHandler card.CardSelected, AddressOf OnCardSelected
                    AddHandler card.CardMoved, AddressOf OnCardMoved
                Next
            Else
                ' =========================================================
                ' CAZUL 2: DIVIZIA ESTE INTACTĂ -> FOLOSIM POZIȚIILE SALVATE
                ' =========================================================
                For Each node In grp
                    Dim card As New EmployeeCard()
                    Dim idSef = If(node.EmployeeData IsNot Nothing AndAlso node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, 0)
                    card.IncarcaDate(node, idSef)

                    Dim pozitie = coordonateSalvate(card.UniqueId)

                    Canvas.SetLeft(card, pozitie.X)
                    Canvas.SetTop(card, pozitie.Y)

                    If pozitie.X < minX Then minX = pozitie.X
                    If pozitie.Y < minY Then minY = pozitie.Y
                    If pozitie.X + 220 > maxX Then maxX = pozitie.X + 260
                    If pozitie.Y + 65 > maxY Then maxY = pozitie.Y + 100

                    OrgCanvas.Children.Add(card)
                    divContainer.IncludedCards.Add(card)
                    ToateCardurile.Add(card)

                    AddHandler card.CardSelected, AddressOf OnCardSelected
                    AddHandler card.CardMoved, AddressOf OnCardMoved
                Next
            End If

            ' 3. Desenăm cutia Diviziei în spatele cardurilor (Identic pentru ambele cazuri)
            If minX <> Double.MaxValue Then
                Dim padding As Double = 35
                Dim border As New Border With {
                    .BorderBrush = New SolidColorBrush(Colors.SteelBlue),
                    .BorderThickness = New Thickness(2),
                    .Background = New SolidColorBrush(Color.FromArgb(20, 70, 130, 180)),
                    .CornerRadius = New CornerRadius(8),
                    .Cursor = Cursors.SizeAll,
                    .Width = Math.Max(350, (maxX - minX) + padding * 2),
                    .Height = Math.Max(100, (maxY - minY) + padding * 2)
                }

                Dim titlu As New TextBlock With {
                    .Text = $"📁 DIVIZIA: {grp.Key.ToUpper()}",
                    .FontWeight = FontWeights.Bold,
                    .FontSize = 13,
                    .Foreground = New SolidColorBrush(Colors.DarkSlateBlue),
                    .Margin = New Thickness(15, 10, 0, 0)
                }
                border.Child = titlu

                Canvas.SetLeft(border, minX - padding)
                Canvas.SetTop(border, minY - padding)
                Panel.SetZIndex(border, -5)
                OrgCanvas.Children.Insert(0, border)

                divContainer.ContainerBorder = border

                Dim isDraggingDiv As Boolean = False
                Dim lastMousePos As Point

                AddHandler border.MouseLeftButtonDown, Sub(sender As Object, e As MouseButtonEventArgs)
                                                           If MainWindow.IsEditMode Then
                                                               isDraggingDiv = True
                                                               lastMousePos = e.GetPosition(OrgCanvas)
                                                               border.CaptureMouse()
                                                               e.Handled = True
                                                           End If
                                                       End Sub

                AddHandler border.MouseMove, Sub(sender As Object, e As MouseEventArgs)
                                                 If isDraggingDiv AndAlso MainWindow.IsEditMode Then
                                                     Dim currentPos = e.GetPosition(OrgCanvas)
                                                     Dim deltaX = currentPos.X - lastMousePos.X
                                                     Dim deltaY = currentPos.Y - lastMousePos.Y

                                                     Canvas.SetLeft(border, Canvas.GetLeft(border) + deltaX)
                                                     Canvas.SetTop(border, Canvas.GetTop(border) + deltaY)

                                                     For Each c In divContainer.IncludedCards
                                                         Canvas.SetLeft(c, Canvas.GetLeft(c) + deltaX)
                                                         Canvas.SetTop(c, Canvas.GetTop(c) + deltaY)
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

        ' PASUL MODIFICAT: Excludem complet angajații cu OrgChartMode = -1
        For Each emp In flatList
            If emp.OrgChartMode <> -1 Then
                dict.Add(emp.EmployeeId, New OrgChartNode With {.EmployeeData = emp})
            End If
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

        ' --- NOU: Păstrăm ID-ul managerului pentru a-l putea da mai departe grupurilor ---
        Dim idManager = If(parentNode.EmployeeData IsNot Nothing, parentNode.EmployeeData.EmployeeId, 0)

        For Each child In parentNode.Subordinates
            If child.EmployeeData IsNot Nothing AndAlso child.EmployeeData.OrgChartMode = 0 Then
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

        ' Folosim un ID negativ care scade, ca fiecare grup să aibă propriul lui ID unic pe panou
        Dim idGrupFictiv As Integer = -1000

        For Each kvp In grupuriAscunse
            Dim groupEmp As New Employee With {
                .DivisionName = parentDiv,
                .DepartmentName = parentDep,
                .RoleNameEN = kvp.Key,
                .EmployeeId = idGrupFictiv,
                .ManagerId = idManager '
            }
            idGrupFictiv -= 1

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

    Private Sub PackDivisionsAndDraw(layouts As List(Of DivisionLayout))
        If layouts Is Nothing OrElse layouts.Count = 0 Then Return

        ' 1. ETAJUL 1: Identificăm "SITE MANAGEMENT" (Vârful Piramidei)
        Dim siteLayout = layouts.FirstOrDefault(Function(l) l.DivisionName.ToUpper().Contains("SITE"))

        ' 2. Eliminăm Site Management din lista temporară pentru a le sorta pe restul
        Dim remainingLayouts = layouts.Where(Function(l) Not l.DivisionName.ToUpper().Contains("SITE")).ToList()

        ' 3. ETAJUL 3: Găsim divizia cea mai mare (Baza Piramidei).
        ' Folosim Height (înălțimea cutiei) ca să determinăm care are cei mai mulți oameni pe verticală
        Dim biggestLayout As DivisionLayout = Nothing
        If remainingLayouts.Count > 0 Then
            biggestLayout = remainingLayouts.OrderByDescending(Function(l) l.Height).First()
            remainingLayouts.Remove(biggestLayout) ' O scoatem și pe ea din listă
        End If

        ' 4. ETAJUL 2: Restul diviziilor formează rândul de mijloc
        Dim middleLayouts = remainingLayouts

        ' 5. MATEMATICA DE CENTRARE A PIRAMIDEI
        Dim SPATIU_X As Double = 80
        Dim SPATIU_Y As Double = 120

        ' Calculăm lățimea totală a rândului de mijloc ca să știm cât de lată e piramida la mijloc
        Dim totalMiddleWidth As Double = 0
        If middleLayouts.Count > 0 Then
            totalMiddleWidth = middleLayouts.Sum(Function(l) l.Width) + (middleLayouts.Count - 1) * SPATIU_X
        End If

        ' Aflăm care din cele 3 etaje este cel mai lat, pentru a stabili Centrul ecranului
        Dim w1 = If(siteLayout IsNot Nothing, siteLayout.Width, 0)
        Dim w2 = totalMiddleWidth
        Dim w3 = If(biggestLayout IsNot Nothing, biggestLayout.Width, 0)
        Dim maxRowWidth = Math.Max(w1, Math.Max(w2, w3))

        ' Axul central va fi la jumătatea celei mai late părți
        Dim CenterX As Double = (maxRowWidth / 2) + 100
        Dim currentY As Double = 50

        ' ========================================================
        ' DESENĂM ETAJUL 1: SITE MANAGEMENT (CENTRAT)
        ' ========================================================
        If siteLayout IsNot Nothing Then
            Dim startX = CenterX - (siteLayout.Width / 2)
            If startX < 50 Then startX = 50 ' Să nu iasă din ecran în stânga

            DrawSingleDivisionBox(siteLayout, startX, currentY)
            currentY += siteLayout.Height + SPATIU_Y
        End If

        ' ========================================================
        ' DESENĂM ETAJUL 2: DIVIZIILE DE MIJLOC (CENTRATE CA GRUP)
        ' ========================================================
        If middleLayouts.Count > 0 Then
            Dim startX = CenterX - (totalMiddleWidth / 2)
            If startX < 50 Then startX = 50

            Dim maxMiddleHeight As Double = 0
            For Each div In middleLayouts
                DrawSingleDivisionBox(div, startX, currentY)
                If div.Height > maxMiddleHeight Then maxMiddleHeight = div.Height

                startX += div.Width + SPATIU_X ' Avansăm spre dreapta pentru următoarea divizie
            Next
            currentY += maxMiddleHeight + SPATIU_Y
        End If

        ' ========================================================
        ' DESENĂM ETAJUL 3: BAZA (CEA MAI MARE DIVIZIE, CENTRATĂ)
        ' ========================================================
        If biggestLayout IsNot Nothing Then
            Dim startX = CenterX - (biggestLayout.Width / 2)
            If startX < 50 Then startX = 50

            DrawSingleDivisionBox(biggestLayout, startX, currentY)
        End If
    End Sub

    Private Sub DrawSingleDivisionBox(div As DivisionLayout, boxX As Double, boxY As Double)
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

        Canvas.SetLeft(border, boxX)
        Canvas.SetTop(border, boxY)
        Panel.SetZIndex(border, -5)
        OrgCanvas.Children.Add(border)

        Dim divContainer As New DivisionGroupContainer With {
            .DivisionKey = div.DivisionName,
            .ContainerBorder = border
        }

        For Each pos In div.Placements
            Dim card As New EmployeeCard()
            Dim idSef = If(pos.Node.EmployeeData.ManagerId.HasValue, pos.Node.EmployeeData.ManagerId.Value, 0)
            card.IncarcaDate(pos.Node, idSef)

            Canvas.SetLeft(card, boxX + pos.X)
            Canvas.SetTop(card, boxY + pos.Y)

            OrgCanvas.Children.Add(card)
            divContainer.IncludedCards.Add(card)
            ToateCardurile.Add(card)

            AddHandler card.CardSelected, AddressOf OnCardSelected
            AddHandler card.CardMoved, AddressOf OnCardMoved
        Next

        ' Logica de drag pentru cutia diviziei (Mod Editare)
        Dim isDraggingDiv As Boolean = False
        Dim lastMousePos As Point

        AddHandler border.MouseLeftButtonDown, Sub(sender As Object, e As MouseButtonEventArgs)
                                                   If MainWindow.IsEditMode Then
                                                       isDraggingDiv = True
                                                       lastMousePos = e.GetPosition(OrgCanvas)
                                                       border.CaptureMouse()
                                                       e.Handled = True
                                                   End If
                                               End Sub

        AddHandler border.MouseMove, Sub(sender As Object, e As MouseEventArgs)
                                         If isDraggingDiv AndAlso MainWindow.IsEditMode Then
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
            ' --- AICI MUTĂM CARDUL FIZIC PE ECRAN ---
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
            UpdateLines()

        Else
            ' --- AICI AM LĂSAT CARDUL DIN MÂNĂ (DROP) ---
            If activeCard.NodeData.IsGroup Then Return ' Ignorăm grupurile fictive

            ' Cutia nevăzută a cardului pe care l-am tras
            Dim rectActive = New Rect(Canvas.GetLeft(activeCard), Canvas.GetTop(activeCard), activeCard.ActualWidth, activeCard.ActualHeight)

            For Each otherCard In ToateCardurile
                If otherCard IsNot activeCard AndAlso Not otherCard.NodeData.IsGroup Then

                    ' Cutia nevăzută a celuilalt card
                    Dim rectOther = New Rect(Canvas.GetLeft(otherCard), Canvas.GetTop(otherCard), otherCard.ActualWidth, otherCard.ActualHeight)

                    ' Dacă se suprapun (s-au ciocnit)...
                    ' Dacă se suprapun (s-au ciocnit)...
                    If rectActive.IntersectsWith(rectOther) Then
                        Dim msg = $"Dorești să îl muți pe '{activeCard.NodeData.EmployeeData.FullName}' sub conducerea lui '{otherCard.NodeData.EmployeeData.FullName}'?"

                        If MessageBox.Show(msg, "Confirmare Reatribuire Șef", MessageBoxButton.YesNo, MessageBoxImage.Question) = MessageBoxResult.Yes Then
                            ' 1. Schimbăm datele în memoria temporară a aplicației
                            activeCard.NodeData.EmployeeData.ManagerId = otherCard.NodeData.EmployeeData.EmployeeId
                            activeCard.NodeData.EmployeeData.DivisionName = otherCard.NodeData.EmployeeData.DivisionName
                            activeCard.NodeData.EmployeeData.DepartmentName = otherCard.NodeData.EmployeeData.DepartmentName

                            ' 2. NOU: Salvăm fizic modificările în fișierul EXCEL!
                            Dim caleaCatreExcel = "C:\Users\carpp\Desktop\New Microsoft Excel Worksheet (2) (1).xlsx"
                            Dim excelModule As New ExcelMockModule()

                            excelModule.UpdateEmployeeInExcel(
                                caleaCatreExcel,
                                activeCard.NodeData.EmployeeData.EmployeeId,
                                otherCard.NodeData.EmployeeData.EmployeeId,
                                otherCard.NodeData.EmployeeData.DivisionName,
                                otherCard.NodeData.EmployeeData.DepartmentName
                            )

                            ' 3. Redesenăm din nou organigrama actualizată
                            RedrawChart()
                        Else
                            UpdateLines() ' Doar actualizăm liniile dacă dă cancel
                        End If
                        Return
                    End If
                End If
            Next

            UpdateLines()
        End If
    End Sub

    Private Sub BtnEditMode_Click(sender As Object, e As RoutedEventArgs)
        IsEditMode = BtnEditMode.IsChecked.GetValueOrDefault()
        If IsEditMode Then
            BtnEditMode.Content = "✏️ Mod Editare: PORNIT"
            BtnEditMode.Background = New SolidColorBrush(Colors.Orange)
        Else
            BtnEditMode.Content = "🔒 Mod Editare: OPRIT"
            BtnEditMode.Background = New SolidColorBrush(Color.FromRgb(248, 113, 113)) ' Roșu
        End If
    End Sub

End Class