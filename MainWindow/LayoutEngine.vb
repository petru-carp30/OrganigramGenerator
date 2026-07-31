Imports OrganigramGenerator.DivisionRenderer

Public Class LayoutEngine

    ' Global layout constants
    Private Const CardWidth As Double = 260
    Private ReadOnly CardHalf As Double = CardWidth / 2
    Private Const HorizontalSpacing As Double = 30
    Private Const DepartmentMaxWidth As Double = 1600
    Private Const VerticalSpacing As Double = 120

    ' Named constants for magic numbers found in the algorithm
    Private Const MinDivisionWidth As Double = 350
    Private Const TopMargin As Double = 50
    Private Const DivisionBottomPadding As Double = 30
    Private Const WrappedRowSpacing As Double = 60
    Private Const LeftMargin As Double = 30
    Private Const DivisionWrapGap As Double = 40
    Private Const LineVerticalGap As Double = 80
    Private Const ChildTopOffset As Double = 120
    Private Const CardHeightApprox As Double = 70
    Private Const CompactTwoColumnWidth As Double = 540
    Private Const CompactColumnGap As Double = 20
    Private Const CompactColumnOffset As Double = 10

    Public Function GenerateDivisionLayouts(allNodes As List(Of OrgChartNode)) As List(Of DivisionLayout)
        Dim groupedNodes = allNodes.GroupBy(Function(n) If(n.EmployeeData IsNot Nothing AndAlso Not String.IsNullOrEmpty(n.EmployeeData.DivisionName), n.EmployeeData.DivisionName, "FĂRĂ DIVIZIE")).ToList()
        Dim layouts As New List(Of DivisionLayout)

        For Each divisionGroup In groupedNodes
            Dim divLayout As New DivisionLayout With {.DivisionName = divisionGroup.Key}

            Dim divNodeIds As New HashSet(Of Integer)(divisionGroup.Select(Function(n) n.EmployeeData.EmployeeId))
            Dim localRoots As New List(Of OrgChartNode)

            For Each node In divisionGroup
                Dim pId = If(node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, -1)
                If Not divNodeIds.Contains(pId) Then
                    localRoots.Add(node)
                End If
            Next

            Dim currentLocalX As Double = LeftMargin
            Dim maxLocalY As Double = 0
            Dim maxDivWidth As Double = MinDivisionWidth

            Dim currentLineStartY As Double = TopMargin
            Dim currentLineMaxBottom As Double = TopMargin

            For Each root In localRoots
                Dim rootWidth = GetLocalTreeWidth(root, divNodeIds)

                ' Dacă avem mai multe ramuri într-o divizie și ele depășesc DepartmentMaxWidth, coboară pe rândul următor
                If currentLocalX + rootWidth > DepartmentMaxWidth AndAlso currentLocalX > LeftMargin Then
                    If currentLocalX > maxDivWidth Then maxDivWidth = currentLocalX
                    currentLocalX = LeftMargin
                    currentLineStartY = currentLineMaxBottom + LineVerticalGap
                    currentLineMaxBottom = currentLineStartY
                End If

                Dim bottomY = PlaceLocalTree(root, currentLocalX, currentLineStartY, divNodeIds, divLayout.Placements)

                If bottomY > currentLineMaxBottom Then currentLineMaxBottom = bottomY
                If bottomY > maxLocalY Then maxLocalY = bottomY

                currentLocalX = CombineWithSpacing(currentLocalX, rootWidth)
            Next

            If currentLocalX > maxDivWidth Then maxDivWidth = currentLocalX

            divLayout.Width = maxDivWidth
            divLayout.Height = maxLocalY + DivisionBottomPadding
            layouts.Add(divLayout)
        Next

        Return layouts
    End Function

    Public Function GetLocalTreeWidth(node As OrgChartNode, allowedIds As HashSet(Of Integer)) As Double
        Dim subordinates = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()

        If subordinates.Count = 0 Then Return CardWidth

        If HasLocalGrandchildren(node, allowedIds) Then
            Dim maxRowWidth As Double = 0
            Dim currentWidth As Double = 0
            Dim count = 0

            For Each s In subordinates
                Dim sWidth = GetLocalTreeWidth(s, allowedIds)

                If currentWidth + sWidth > DepartmentMaxWidth AndAlso count > 0 Then
                    If currentWidth > maxRowWidth Then maxRowWidth = currentWidth
                    currentWidth = 0
                    count = 0
                End If

                currentWidth = CombineWithSpacing(currentWidth, sWidth)
                count += 1
            Next
            If currentWidth > maxRowWidth Then maxRowWidth = currentWidth

            Return Math.Max(CardWidth, maxRowWidth - HorizontalSpacing)
        Else
            ' Dacă sunt doar muncitori/specialiști, îi punem pe 2 coloane
            If subordinates.Count = 1 Then Return CardWidth
            Return CompactTwoColumnWidth ' (260 lățime + 260 lățime + spațiu)
        End If
    End Function

    Public Function PlaceLocalTree(node As OrgChartNode, startX As Double, y As Double, allowedIds As HashSet(Of Integer), placements As List(Of LocalPosition)) As Double
        Dim subordinates = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
        Dim treeWidth = GetLocalTreeWidth(node, allowedIds)

        ' Centrăm cardul șefului relativ la lățimea ramurii lui
        Dim cardX = startX + (treeWidth / 2) - CardHalf
        placements.Add(New LocalPosition With {.node = node, .X = cardX, .y = y})

        Dim maxBottom = y + CardHeightApprox
        Dim childY = y + ChildTopOffset

        If subordinates.Count = 0 Then Return maxBottom

        If HasLocalGrandchildren(node, allowedIds) Then
            ' --- AȘEZARE DEPARTAMENTE (CU WRAP LA LIMITĂ) ---
            Dim currentX = startX
            Dim currentLineStartY = childY
            Dim currentLineMaxBottom = childY
            Dim countOnLine = 0

            For Each child In subordinates
                Dim sWidth = GetLocalTreeWidth(child, allowedIds)

                If currentX - startX + sWidth > DepartmentMaxWidth AndAlso countOnLine > 0 Then
                    currentX = startX
                    currentLineStartY = currentLineMaxBottom + WrappedRowSpacing
                    currentLineMaxBottom = currentLineStartY
                    countOnLine = 0
                End If

                Dim bottom = PlaceLocalTree(child, currentX, currentLineStartY, allowedIds, placements)
                If bottom > currentLineMaxBottom Then currentLineMaxBottom = bottom
                If bottom > maxBottom Then maxBottom = bottom

                currentX = CombineWithSpacing(currentX, sWidth)
                countOnLine += 1
            Next
        Else
            ' --- AȘEZARE COMPACTĂ PE 2 COLOANE (PENTRU ANGAJAȚI SIMPLI) ---
            Dim nextY = childY
            Dim centerBase = startX + (treeWidth / 2)

            For i As Integer = 0 To subordinates.Count - 1
                Dim child = subordinates(i)
                Dim isLeft = (i Mod 2 = 0)

                Dim boxStartX As Double
                If subordinates.Count = 1 Then
                    boxStartX = centerBase - CardHalf ' Centrat perfect
                Else
                    boxStartX = If(isLeft, centerBase - (CardWidth + CompactColumnOffset), centerBase + CompactColumnOffset) ' Stânga / Dreapta
                End If

                Dim bottom = PlaceLocalTree(child, boxStartX, nextY, allowedIds, placements)
                If bottom > maxBottom Then maxBottom = bottom

                If Not isLeft OrElse i = subordinates.Count - 1 Then
                    nextY = maxBottom + CompactColumnGap ' Coborâm linia după ce am completat cele 2 coloane
                End If
            Next
        End If

        Return maxBottom
    End Function

    Private Function HasLocalGrandchildren(node As OrgChartNode, allowedIds As HashSet(Of Integer)) As Boolean
        Dim subordinates = node.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
        For Each child In subordinates
            Dim grandSubordinates = child.Subordinates.Where(Function(s) allowedIds.Contains(s.EmployeeData.EmployeeId)).ToList()
            If grandSubordinates.Count > 0 Then Return True
        Next
        Return False
    End Function

    ' Helper to combine a value with an added width plus the horizontal spacing.
    Private Function CombineWithSpacing(baseValue As Double, addWidth As Double) As Double
        Return baseValue + addWidth + HorizontalSpacing
    End Function

End Class
