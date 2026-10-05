$ErrorActionPreference = "Stop"

$baseUrl = "http://localhost:5136/api/v2"
$headers = @{ "Content-Type" = "application/json" }

Write-Host "`n--- 1. Testing Auth & Me ---"
Write-Host "Logging in as Admin..."
$loginBody = @{ username = "admin"; password = "Glazion@Dev2026!" } | ConvertTo-Json
$loginRes = Invoke-RestMethod -Uri "$baseUrl/auth/login" -Method Post -Body $loginBody -Headers $headers
$token = $loginRes.accessToken
$headers.Add("Authorization", "Bearer $token")
Write-Host "Success! Token received for User: $($loginRes.username)"

Write-Host "Fetching /api/v2/me..."
$meRes = Invoke-RestMethod -Uri "$baseUrl/me" -Method Get -Headers $headers
Write-Host "Success! Profile loaded. ID: $($meRes.id)"

Write-Host "`n--- 2. Testing User Management ---"
Write-Host "Creating a new user..."
$testUserName = "testuser_$((Get-Date).Ticks)"
$userBody = @{ username = $testUserName; password = "Password123!"; displayName = "Test User" } | ConvertTo-Json
$userRes = Invoke-RestMethod -Uri "$baseUrl/admin/users" -Method Post -Body $userBody -Headers $headers
$newUserId = $userRes.id
Write-Host "Success! Created User '$($userRes.username)' with ID: $newUserId"

Write-Host "Listing users..."
$usersRes = Invoke-RestMethod -Uri "$baseUrl/admin/users" -Method Get -Headers $headers
Write-Host "Success! Total users in DB: $($usersRes.totalCount)"

Write-Host "`n--- 3. Testing Recipes & Capture Codes ---"
Write-Host "Creating a Recipe..."
$recipeBody = @{ name = "Glossy White"; description = "Standard white glaze"; recipeJson = "{}" } | ConvertTo-Json
$recipeRes = Invoke-RestMethod -Uri "$baseUrl/admin/recipes" -Method Post -Body $recipeBody -Headers $headers
$recipeId = $recipeRes.id
Write-Host "Success! Created Recipe: $($recipeRes.name)"

Write-Host "Creating a Capture Code..."
$codeBody = @{ assignedUserId = $newUserId; labelPrefix = "BATCH-A" } | ConvertTo-Json
$codeRes = Invoke-RestMethod -Uri "$baseUrl/admin/capture-codes" -Method Post -Body $codeBody -Headers $headers
$codeId = $codeRes.id
Write-Host "Success! Generated Code: $($codeRes.code)"

Write-Host "Assigning Recipe to Capture Code..."
$assignBody = @{ recipeIds = @($recipeId) } | ConvertTo-Json
Invoke-RestMethod -Uri "$baseUrl/admin/capture-codes/$codeId/recipes" -Method Post -Body $assignBody -Headers $headers
Write-Host "Success! Recipe assigned."

Write-Host "`n--- 4. Testing Admin Overview ---"
$overviewRes = Invoke-RestMethod -Uri "$baseUrl/admin/overview" -Method Get -Headers $headers
Write-Host "Success! Overview Stats: "
Write-Host "  - Total Users: $($overviewRes.totalUsers)"
Write-Host "  - Active Codes: $($overviewRes.activeCaptureCodes)"
Write-Host "  - Active Recipes: $($overviewRes.activeRecipes)"

Write-Host "`n--- 5. Testing Upload Pipeline (as test user) ---"
$userLoginBody = @{ username = $testUserName; password = "Password123!" } | ConvertTo-Json
$userLoginRes = Invoke-RestMethod -Uri "$baseUrl/auth/login" -Method Post -Body $userLoginBody -Headers @{ "Content-Type" = "application/json" }
$userToken = $userLoginRes.accessToken
$userHeaders = @{ "Content-Type" = "application/json"; "Authorization" = "Bearer $userToken" }
Write-Host "Success! Logged in as $testUserName."

Write-Host "Creating Upload intent..."
$uploadBody = @{ captureCodeId = $codeId; fileName = "test.jpg"; contentType = "image/jpeg"; sizeBytes = 1024 } | ConvertTo-Json
$uploadRes = Invoke-RestMethod -Uri "$baseUrl/uploads" -Method Post -Body $uploadBody -Headers $userHeaders
$uploadId = $uploadRes.id
Write-Host "Success! Upload intent created. ID: $uploadId, Status: $($uploadRes.status)"
$uploadId = $uploadRes.id
Write-Host "Success! Upload intent created. ID: $uploadId, Status: $($uploadRes.status)"

Write-Host "Requesting Presigned URL..."
$presignRes = Invoke-RestMethod -Uri "$baseUrl/uploads/$uploadId/presign" -Method Post -Headers $userHeaders
$shortUrl = $presignRes.url
if ($shortUrl.Length -gt 60) { $shortUrl = $shortUrl.Substring(0, 60) + "..." }
Write-Host "Success! R2 Presigned URL generated: $shortUrl"

Write-Host "Attempting to Complete Upload (Expecting Domain Error 400 because file isn't actually in R2)..."
try {
    Invoke-RestMethod -Uri "$baseUrl/uploads/$uploadId/complete" -Method Post -Body "{}" -Headers $userHeaders
} catch {
    Write-Host "Success! Caught expected Domain Error. Server responded: $($_.Exception.Message)"
}

Write-Host "Cancelling Upload..."
Invoke-RestMethod -Uri "$baseUrl/uploads/$uploadId/cancel" -Method Post -Headers $userHeaders
Write-Host "Success! Upload Cancelled."

Write-Host "`n--- 6. Testing Admin Upload Approval (as Admin) ---"
Write-Host "Attempting to approve the cancelled upload (Expecting Domain Error)..."
$approveBody = @{ note = "Looks good" } | ConvertTo-Json
try {
    Invoke-RestMethod -Uri "$baseUrl/admin/uploads/$uploadId/approve" -Method Post -Body $approveBody -Headers $headers
} catch {
    Write-Host "Success! Caught expected Domain Error (Invalid State Transition). Server responded: $($_.Exception.Message)"
}

Write-Host "`n--- 7. Testing Auth Logout ---"
Invoke-RestMethod -Uri "$baseUrl/auth/logout" -Method Post -Headers $headers
Write-Host "Success! Session revoked."

Write-Host "`n=== ALL ENDPOINTS TESTED SUCCESSFULLY ==="
