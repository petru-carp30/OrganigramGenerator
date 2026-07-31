' File: DatabaseModule.vb
Imports System.Data.SqlClient
Imports System.Collections.Generic

Public Class DatabaseModule

    ' Update with your actual credentials
    Private Const ConnectionString As String = "Server=185.146.86.140;Database=DEVS-AVAX-RO;User Id=YOUR_USER;Password=YOUR_PASSWORD;"

    Public Function ExtractOrgChartData() As List(Of Employee)
        Dim employeeList As New List(Of Employee)()

        Dim querySql As String = "
            WITH DepartmentHierarchy AS (
                SELECT csID, csName, csParrentID, csHeadID
                FROM [DEVS-AVAX-RO].[dbo].[CompanyStructures]
                WHERE csID = 1
                UNION ALL
                SELECT child.csID, child.csName, child.csParrentID, child.csHeadID
                FROM [DEVS-AVAX-RO].[dbo].[CompanyStructures] as child
                INNER JOIN DepartmentHierarchy parent ON child.csParrentID = parent.csID
            )
            SELECT 
                p.pID AS EmployeeId,
                LTRIM(RTRIM(ISNULL(p.pFirstName, '') + ' ' + ISNULL(p.pMidName, '') + ' ' + ISNULL(p.pLastName, ''))) AS FullName,
                r.hrInternalRoleID AS DivisionId,
                r.hrInternalName AS DivisionName,
                d.csID AS DepartmentId,
                d.csName AS DepartmentName,
                p.pPicID AS PhotoId,
                p.mID AS ManagerId,
                rl.roleID AS RoleId,
                rl.roleName AS RoleNameEN,
                CASE 
                    WHEN UPPER(rl.roleName) LIKE '%SITE MANAGER%' THEN 0
                    WHEN UPPER(rl.roleName) LIKE '%MANAGER%' OR UPPER(rl.roleName) LIKE '%HEAD%' OR UPPER(rl.roleName) LIKE '%CHIEF%' THEN 1
                    WHEN UPPER(rl.roleName) LIKE '%ENGINEER%' OR UPPER(rl.roleName) LIKE '%FOREMAN%' OR UPPER(rl.roleName) LIKE '%SUPERVISOR%' OR UPPER(rl.roleName) LIKE '%COORDINATOR%' THEN 2
                    WHEN UPPER(rl.roleName) LIKE '%SPECIALIST%' OR UPPER(rl.roleName) LIKE '%STOREKEEPER%' OR UPPER(rl.roleName) LIKE '%ADMIN%' OR UPPER(rl.roleName) LIKE '%IT%' OR UPPER(rl.roleName) LIKE '%INSPECTOR%' THEN 3
                    WHEN UPPER(rl.roleName) LIKE '%WORKER%' OR UPPER(rl.roleName) LIKE '%CARPENTER%' OR UPPER(rl.roleName) LIKE '%INSTALLER%' OR UPPER(rl.roleName) LIKE '%WELDER%' OR UPPER(rl.roleName) LIKE '%CLEANING%' OR UPPER(rl.roleName) LIKE '%DRIVER%' THEN 4
                    ELSE 99
                END AS HierarchyLevel,
                CASE 
                    WHEN UPPER(rl.roleName) LIKE '%WORKER%' OR UPPER(rl.roleName) LIKE '%CARPENTER%' OR UPPER(rl.roleName) LIKE '%INSTALLER%' OR UPPER(rl.roleName) LIKE '%WELDER%' THEN 1
                    ELSE 0
                END AS NeedsGrouping
            FROM [DEVS-AVAX-RO].[dbo].[People] as p
            INNER JOIN DepartmentHierarchy d ON p.dID = d.csID
            LEFT JOIN [DEVS-AVAX-RO].[dbo].[HR_InternalRoles] r ON p.hrIntRoleID = r.hrInternalRoleID
            LEFT JOIN [DEVS-AVAX-RO].[dbo].[PeopleRoleMatrix] prm ON p.pID = prm.personID AND prm.isMain = 1
            LEFT JOIN [DEVS-AVAX-RO].[dbo].[Roles] rl ON prm.roleID = rl.roleID
            WHERE ISNULL(p.pStatusID, 0) NOT IN (2, 3, 4)
            OPTION (MAXRECURSION 0);"

        Using connection As New SqlConnection(ConnectionString)
            Using command As New SqlCommand(querySql, connection)
                connection.Open()

                Using reader As SqlDataReader = command.ExecuteReader()
                    While reader.Read()
                        Dim emp As New Employee()

                        emp.EmployeeId = Convert.ToInt32(reader("EmployeeId"))
                        Dim rawName As String = reader("FullName").ToString()
                        emp.FullName = rawName.Replace("  ", " ").Trim()
                        emp.DepartmentId = Convert.ToInt32(reader("DepartmentId"))
                        emp.DepartmentName = reader("DepartmentName").ToString()

                        emp.DivisionId = GetNullableInt(reader("DivisionId"))
                        emp.DivisionName = GetNullableString(reader("DivisionName"))
                        emp.PhotoId = GetNullableInt(reader("PhotoId"))
                        emp.ManagerId = GetNullableInt(reader("ManagerId"))
                        emp.RoleId = GetNullableInt(reader("RoleId"))
                        emp.RoleNameEN = GetNullableString(reader("RoleNameEN"))

                        emp.HierarchyLevel = Convert.ToInt32(reader("HierarchyLevel"))
                        emp.NeedsGrouping = Convert.ToBoolean(reader("NeedsGrouping"))
                        emp.OrgChartMode = Convert.ToInt32(reader("OrgChartMode"))
                        emp.CardColorHex = GetNullableString(reader("CardColorHex"))

                        employeeList.Add(emp)
                    End While
                End Using
            End Using
        End Using

        Return employeeList
    End Function

    Private Function GetNullableInt(dbValue As Object) As Integer?
        If IsDBNull(dbValue) Then Return Nothing
        Return Convert.ToInt32(dbValue)
    End Function

    Private Function GetNullableString(dbValue As Object) As String
        If IsDBNull(dbValue) Then Return String.Empty
        Return dbValue.ToString()
    End Function

End Class