Imports OrganigramGenerator.DivisionRenderer

Public Class LayoutEngine

    ' Dimensiuni reale ale cardului (EmployeeCard.xaml are Width=220, Height=65)
    Private Const CardWidth As Double = 220
    Private ReadOnly CardHalf As Double = CardWidth / 2
    Private Const CardHeight As Double = 65

    ' Spațieri optimizate pentru un arbore compact
    Private Const HorizontalSpacing As Double = 25
    Private Const VerticalSpacing As Double = 85
    Private Const CompactColumnGap As Double = 15
    Private Const RowSpacing As Double = 15

    ' Limita maximă de sub-manageri / echipe pe un singur rând orizontal
    Private Const MaxChildrenPerRow As Integer = 3

    ' Margini divizie
    Private Const MinDivisionWidth As Double = 300
    Private Const TopMargin As Double = 40
    Private Const LeftMargin As Double = 25
    Private Const DivisionBottomPadding As Double = 30

    ''' <summary>
    ''' Generează pozițiile tuturor diviziilor din organigramă.
    ''' </summary>
    Public Function GenerateDivisionLayouts(allNodes As List(Of OrgChartNode)) As List(Of DivisionLayout)
        Dim groupedNodes = allNodes.GroupBy(Function(n) If(n.EmployeeData IsNot Nothing AndAlso Not String.IsNullOrEmpty(n.EmployeeData.DivisionName), n.EmployeeData.DivisionName, "FĂRĂ DIVIZIE")).ToList()
        Dim layouts As New List(Of DivisionLayout)

        For Each divisionGroup In groupedNodes
            Dim divLayout As New DivisionLayout With {.DivisionName = divisionGroup.Key}
            Dim allowedIds As New HashSet(Of Integer)(divisionGroup.Select(Function(n) n.EmployeeData.EmployeeId))

            ' Găsim managerii principali ai diviziei
            Dim topManagers = divisionGroup.Where(Function(n) Not n.EmployeeData.ManagerId.HasValue OrElse Not allowedIds.Contains(n.EmployeeData.ManagerId.Value)).ToList()

            Dim currentX As Double = LeftMargin
            Dim maxDivHeight As Double = TopMargin

            For Each topManager In topManagers
                Dim treeWidth = CalculateSubtreeWidth(topManager, allowedIds)
                Dim bottomY = PlaceLocalTree(topManager, currentX, TopMargin, allowedIds, divLayout.Placements)

                If bottomY > maxDivHeight Then maxDivHeight = bottomY
                currentX += treeWidth + HorizontalSpacing
            Next

            divLayout.Width = Math.Max(MinDivisionWidth, currentX)
            divLayout.Height = maxDivHeight + DivisionBottomPadding
            layouts.Add(divLayout)
        Next

        Return layouts
    End Function

    ''' <summary>
    ''' Calculează lățimea maximă necesară pentru un sub-arbore ținând cont de împachetarea pe rânduri.
    ''' </summary>
    Private Function CalculateSubtreeWidth(node As OrgChartNode, allowedIds As HashSet(Of Integer)) As Double
        Dim subordinates = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
        If subordinates.Count = 0 Then Return CardWidth

        If HasLocalGrandchildren(node, allowedIds) Then
            ' Calculăm lățimea rândurilor formate (maxim MaxChildrenPerRow echipe per rând)
            Dim maxRowWidth As Double = CardWidth

            For i As Integer = 0 To subordinates.Count - 1 Step MaxChildrenPerRow
                Dim chunk = subordinates.Skip(i).Take(MaxChildrenPerRow).ToList()
                Dim chunkWidth As Double = 0
                For Each child In chunk
                    chunkWidth += CalculateSubtreeWidth(child, allowedIds)
                Next
                chunkWidth += (chunk.Count - 1) * HorizontalSpacing
                If chunkWidth > maxRowWidth Then maxRowWidth = chunkWidth
            Next

            Return Math.Max(CardWidth, maxRowWidth)
        Else
            ' Grup de angajați frunză (limitat la max 3 coloane)
            Dim cols As Integer = GetLeafGroupColumns(subordinates.Count)
            Dim groupWidth As Double = cols * CardWidth + (cols - 1) * CompactColumnGap
            Return Math.Max(CardWidth, groupWidth)
        End If
    End Function

    ''' <summary>
    ''' Limitează numărul de coloane pentru un grup de executivi (max 3 coloane pe orizontală).
    ''' </summary>
    Private Function GetLeafGroupColumns(subordinateCount As Integer) As Integer
        If subordinateCount <= 1 Then
            Return 1
        ElseIf subordinateCount <= 4 Then
            Return 2
        Else
            Return 3 ' Cap la 3 coloane pentru a nu extinde pe orizontală
        End If
    End Function

    ''' <summary>
    ''' Plasează nodurile în spațiu cu wrapping automat pe mai multe rânduri.
    ''' </summary>
    Private Function PlaceLocalTree(node As OrgChartNode, startX As Double, startY As Double, allowedIds As HashSet(Of Integer), placements As List(Of LocalPosition)) As Double
        Dim treeWidth As Double = CalculateSubtreeWidth(node, allowedIds)

        ' Managerul se așează exact pe mijlocul lățimii alocate
        Dim nodeX As Double = startX + (treeWidth / 2) - CardHalf
        placements.Add(New LocalPosition With {.Node = node, .X = nodeX, .Y = startY})

        Dim subordinates = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
        If subordinates.Count = 0 Then
            Return startY + CardHeight
        End If

        Dim nextY As Double = startY + VerticalSpacing

        If HasLocalGrandchildren(node, allowedIds) Then
            ' WRAPPING MULTI-RÂND PENTRU SUB-MANAGERI
            Dim currentY As Double = nextY

            For i As Integer = 0 To subordinates.Count - 1 Step MaxChildrenPerRow
                Dim chunk = subordinates.Skip(i).Take(MaxChildrenPerRow).ToList()

                ' Calculăm lățimea rândului curent
                Dim rowWidth As Double = 0
                For Each child In chunk
                    rowWidth += CalculateSubtreeWidth(child, allowedIds)
                Next
                rowWidth += (chunk.Count - 1) * HorizontalSpacing

                ' Centram rândul curent de echipe sub manager
                Dim currentChildX As Double = startX + (treeWidth / 2) - (rowWidth / 2)
                Dim rowMaxBottom As Double = currentY

                For Each child In chunk
                    Dim childWidth = CalculateSubtreeWidth(child, allowedIds)
                    Dim childBottom = PlaceLocalTree(child, currentChildX, currentY, allowedIds, placements)
                    If childBottom > rowMaxBottom Then rowMaxBottom = childBottom
                    currentChildX += childWidth + HorizontalSpacing
                Next

                ' Rândul următor de sub-manageri începe sub cel mai adânc element din rândul anterior
                currentY = rowMaxBottom + RowSpacing
            Next

            Return currentY
        Else
            ' GRILĂ COMPACTĂ PENTRU ANGAJAȚI FRUNZĂ (MAX 3 COLOANE)
            Dim cols As Integer = GetLeafGroupColumns(subordinates.Count)
            Dim groupWidth As Double = cols * CardWidth + (cols - 1) * CompactColumnGap
            Dim groupStartX As Double = startX + (treeWidth / 2) - (groupWidth / 2)
            Dim rowStep As Double = CardHeight + RowSpacing
            Dim maxBottom As Double = nextY

            For i As Integer = 0 To subordinates.Count - 1
                Dim child = subordinates(i)
                Dim col As Integer = i Mod cols
                Dim row As Integer = i \ cols

                Dim posX As Double = groupStartX + col * (CardWidth + CompactColumnGap)
                Dim posY As Double = nextY + row * rowStep

                placements.Add(New LocalPosition With {.Node = child, .X = posX, .Y = posY})

                Dim cardBottom As Double = posY + CardHeight
                If cardBottom > maxBottom Then maxBottom = cardBottom
            Next

            Return maxBottom
        End If
    End Function

    Private Function HasLocalGrandchildren(node As OrgChartNode, allowedIds As HashSet(Of Integer)) As Boolean
        Dim subordinates = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
        For Each child In subordinates
            Dim grandSubordinates = child.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
            If grandSubordinates.Count > 0 Then Return True
        Next
        Return False
    End Function

End Class