$ErrorActionPreference = "Stop"
$baseUrl = "https://glazion-api-prod-production.up.railway.app"

Write-Host "1. Testing Login..."
$loginPayload = @{
    Username = "admin"
    Password = "glazionstudio"
} | ConvertTo-Json

try {
    $loginResponse = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/auth/login" -Body $loginPayload -ContentType "application/json"
    $token = $loginResponse.tokens.accessToken
    Write-Host "Login successful! Token: $($token.Substring(0, 10))..." -ForegroundColor Green
} catch {
    Write-Host "Login failed: $_" -ForegroundColor Red
    $responseStream = $_.Exception.Response.GetResponseStream()
    $reader = New-Object System.IO.StreamReader($responseStream)
    Write-Host $reader.ReadToEnd() -ForegroundColor Red
    exit
}

$headers = @{
    Authorization = "Bearer $token"
}

Write-Host "`n2. Testing Get Current User..."
try {
    $meResponse = Invoke-RestMethod -Method Get -Uri "$baseUrl/api/v2/me" -Headers $headers
    Write-Host "User fetched: $($meResponse.username) ($($meResponse.role))" -ForegroundColor Green
    $adminId = $meResponse.id
} catch {
    Write-Host "Get current user failed: $_" -ForegroundColor Red
    exit
}

Write-Host "`n3. Testing Create User..."
$createUserPayload = @{
    Username = "testuser"
    Password = "SecurePassword123!"
    DisplayName = "Test User"
} | ConvertTo-Json

try {
    $createUserResponse = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/admin/users" -Body $createUserPayload -ContentType "application/json" -Headers $headers
    $testUserId = $createUserResponse.id
    Write-Host "User created! ID: $testUserId" -ForegroundColor Green
} catch {
    Write-Host "Create User failed (might exist): $_" -ForegroundColor Yellow
    # Fetch user if exists
    $usersResponse = Invoke-RestMethod -Method Get -Uri "$baseUrl/api/v2/admin/users" -Headers $headers
    $testUserId = ($usersResponse.items | Where-Object { $_.username -eq "testuser" }).id
    Write-Host "Using existing user ID: $testUserId" -ForegroundColor Green
}

Write-Host "`n4. Testing Create Capture Code..."
$createCodePayload = @{
    AssignedUserId = $testUserId
    LabelPrefix = "TestCode"
} | ConvertTo-Json

try {
    $createCodeResponse = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/admin/capture-codes" -Body $createCodePayload -ContentType "application/json" -Headers $headers
    $codeId = $createCodeResponse.id
    Write-Host "Code created! ID: $codeId, Code: $($createCodeResponse.plainCode)" -ForegroundColor Green
} catch {
    Write-Host "Create Capture Code failed: $_" -ForegroundColor Red
    $responseStream = $_.Exception.Response.GetResponseStream()
    $reader = New-Object System.IO.StreamReader($responseStream)
    Write-Host $reader.ReadToEnd() -ForegroundColor Red
    exit
}

Write-Host "`n5. Testing List Capture Codes..."
try {
    $listResponse = Invoke-RestMethod -Method Get -Uri "$baseUrl/api/v2/admin/capture-codes" -Headers $headers
    Write-Host "Codes listed! Found $($listResponse.items.Count) codes." -ForegroundColor Green
} catch {
    Write-Host "List Capture Codes failed: $_" -ForegroundColor Red
    exit
}

Write-Host "`n6. Testing Revoke Capture Code..."
try {
    $revokeResponse = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/admin/capture-codes/$codeId/revoke" -Headers $headers -ContentType "application/json"
    Write-Host "Code revoked successfully!" -ForegroundColor Green
} catch {
    Write-Host "Revoke Capture Code failed: $_" -ForegroundColor Red
    exit
}

Write-Host "`nAll tests completed successfully!" -ForegroundColor Cyan
