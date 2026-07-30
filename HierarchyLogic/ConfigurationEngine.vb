' File: ConfigurationEngine.vb

Public Enum RoleCategory
    SiteManager = 0
    DepartmentManager = 1
    StandaloneDirectReport = 2 ' Contabil, HR, Traducător
    Skilled_Level1 = 3         ' Ingineri, Maiștri
    Skilled_Level2 = 4         ' Tehnicieni
    Unskilled = 5              ' Muncitori, Suport
    Hidden = 99                ' Nu apare pe organigramă deloc
End Enum

Public Class ConfigurationEngine

    Public Function GetRoleConfig(roleName As String) As RoleCategory
        If String.IsNullOrEmpty(roleName) Then Return RoleCategory.Unskilled

        Dim r = roleName.ToUpper().Trim()

        ' 1. Ce ascundem complet
        If r.Contains("CLEANING") OrElse r.Contains("VISITOR") Then
            Return RoleCategory.Hidden
        End If

        ' 2. Funcțiile direct sub manager (Standalone)
        If r.Contains("TRANSLATOR") OrElse r.Contains("TIME KEEPER") OrElse r.Contains("ACCOUNTANT") OrElse r.Contains("HR") Then
            Return RoleCategory.StandaloneDirectReport
        End If

        ' 3. Managerii
        If r.Contains("SITE MANAGER") Then Return RoleCategory.SiteManager
        If r.Contains("MANAGER") Then Return RoleCategory.DepartmentManager

        ' 4. Ramura Skilled
        If r.Contains("ENGINEER") OrElse r.Contains("FOREMAN") Then
            Return RoleCategory.Skilled_Level1
        End If
        If r.Contains("TECHNICIAN") OrElse r.Contains("OPERATOR") OrElse r.Contains("ELECTRICIAN") Then
            Return RoleCategory.Skilled_Level2
        End If

        ' 5. Restul lumii
        Return RoleCategory.Unskilled
    End Function

End Class