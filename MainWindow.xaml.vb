Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Shapes
Imports OrganigramGenerator.DivisionRenderer
Imports OrganigramGenerator.ConnectionManager

Public Class MainWindow
    Inherits Window

    ' --- STRUCTURI PENTRU NOUL SISTEM DE LAYOUT ---
    Private activeConnections As New List(Of Connection)
    Private ToateCardurile As New List(Of EmployeeCard)
    Private ReadOnly SelectedCards As New List(Of EmployeeCard)
    Private _selectionManager As CardSelectionManager
    Private DivisionContainers As New List(Of DivisionGroupContainer)


    Private Property IsEditMode As Boolean = False
    Private FlatEmployeesList As New List(Of Employee) ' Memoria aplicației

    Private _renderer As DivisionRenderer
    Private ReadOnly _layoutEngine As New LayoutEngine() ' <<< adăugat

    Private ReadOnly configFilePath As String = IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "layout_config.txt")

    Public Sub New()
        InitializeComponent()
        _selectionManager = New CardSelectionManager(SelectedCards)
        ' Nu inițializăm renderer aici; îl creăm în Loaded când OrgCanvas este gata
    End Sub

    Private Sub MainWindow_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        ' Asigurăm colecțiile și canvas-ul sunt gata, apoi construim renderer-ul
        _renderer = New DivisionRenderer(
            OrgCanvas,
            ToateCardurile,
            DivisionContainers,
            AddressOf OnCardSelected_Handler,
            AddressOf OnCardMoved_Handler,
            AddressOf UpdateLines,
            Function() Me.IsEditMode
        )
        _selectionManager = New CardSelectionManager(SelectedCards)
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
            Dim layouts = _layoutEngine.GenerateDivisionLayouts(finalNodes)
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
                Dim layoutGenerat = _layoutEngine.GenerateDivisionLayouts(noduriDivizie)(0)

                For Each pos In layoutGenerat.Placements
                    Dim card As New EmployeeCard()
                    card.IsEditMode = Me.IsEditMode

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

                    ' Atașăm handler-ele cu semnătura corectă
                    AddHandler card.CardSelected, AddressOf OnCardSelected_Handler
                    AddHandler card.CardMoved, AddressOf OnCardMoved_Handler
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

                    AddHandler card.CardSelected, AddressOf OnCardSelected_Handler
                    AddHandler card.CardMoved, AddressOf OnCardMoved_Handler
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
                                                           If Me.IsEditMode Then
                                                               isDraggingDiv = True
                                                               lastMousePos = e.GetPosition(OrgCanvas)
                                                               border.CaptureMouse()
                                                               e.Handled = True
                                                           End If
                                                       End Sub

                AddHandler border.MouseMove, Sub(sender As Object, e As MouseEventArgs)
                                                 If isDraggingDiv AndAlso Me.IsEditMode Then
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
                .ManagerId = idManager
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

    Public Sub PackDivisionsAndDraw(layouts As List(Of DivisionLayout))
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
            _renderer.DrawSingleDivisionBox(siteLayout, startX, currentY)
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
                _renderer.DrawSingleDivisionBox(div, startX, currentY)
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

            _renderer.DrawSingleDivisionBox(biggestLayout, startX, currentY)
        End If
    End Sub

    ' --- 7. MUTAREA INDIVIDUALĂ A CARDURILOR ---
    Private Sub OnCardSelected_Handler(sender As Object, e As Boolean)
        Dim card = TryCast(sender, EmployeeCard)
        If card Is Nothing Then Return

        Dim ctrlPressed = Keyboard.IsKeyDown(Key.LeftCtrl) OrElse Keyboard.IsKeyDown(Key.RightCtrl)
        _selectionManager.SelectCard(card, e)
    End Sub

    Private Sub OnCardMoved_Handler(sender As Object, e As Point)
        Dim card = TryCast(sender, EmployeeCard)
        If card Is Nothing Then Return

        Dim deltaX As Double = e.X
        Dim deltaY As Double = e.Y

        Dim currentX As Double = Canvas.GetLeft(card)
        Dim currentY As Double = Canvas.GetTop(card)

        Canvas.SetLeft(card, currentX + deltaX)
        Canvas.SetTop(card, currentY + deltaY)

        UpdateLines()
    End Sub



    Private Sub BtnEditMode_Click(sender As Object, e As RoutedEventArgs)
        IsEditMode = BtnEditMode.IsChecked.GetValueOrDefault()
        If IsEditMode Then
            BtnEditMode.Content = "✏️ Mod Editare: PORNIT"
            BtnEditMode.Background = New SolidColorBrush(Colors.Orange)
        Else
            BtnEditMode.Content = "🔒 Mod Editare: OPRIT"
            BtnEditMode.Background = New SolidColorBrush(Color.FromRgb(248, 113, 113))
        End If

        ' Actualizăm fiecare card existent
        For Each card In ToateCardurile
            card.IsEditMode = IsEditMode
        Next
    End Sub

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


End Class
