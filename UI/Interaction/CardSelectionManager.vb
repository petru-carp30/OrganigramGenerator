Public Class CardSelectionManager

    Private ReadOnly _selectedCards As IList(Of EmployeeCard)

    Public Sub New(selectedCards As IList(Of EmployeeCard))
        _selectedCards = selectedCards
    End Sub

    ''' <summary>
    ''' Selectează un card. Dacă ctrlPressed = True atunci facem toggle,
    ''' altfel selectăm doar acel card (deselectăm restul).
    ''' </summary>
    Public Sub SelectCard(card As EmployeeCard, ctrlPressed As Boolean)
        If card Is Nothing Then Return

        If Not ctrlPressed Then
            ' deselectăm toate celelalte
            For Each c In _selectedCards.ToList()
                c.IsSelected = False
            Next
            _selectedCards.Clear()

            ' selectăm cardul curent
            card.IsSelected = True
            _selectedCards.Add(card)
        Else
            ' toggle
            If _selectedCards.Contains(card) Then
                card.IsSelected = False
                _selectedCards.Remove(card)
            Else
                card.IsSelected = True
                _selectedCards.Add(card)
            End If
        End If
    End Sub

    Public Sub ClearSelection()
        For Each c In _selectedCards.ToList()
            c.IsSelected = False
        Next
        _selectedCards.Clear()
    End Sub

    Public ReadOnly Property SelectedCards As IList(Of EmployeeCard)
        Get
            Return _selectedCards
        End Get
    End Property

End Class
