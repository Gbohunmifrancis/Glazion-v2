$ErrorActionPreference = "Stop"
$baseUrl = "https://glazion-api-prod-production.up.railway.app"

Write-Host "1. Logging in as testuser..."
$loginPayload = @{ Username = "testuser"; Password = "SecurePassword123!" } | ConvertTo-Json
$loginResponse = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/auth/login" -Body $loginPayload -ContentType "application/json"
$token = $loginResponse.tokens.accessToken
$headers = @{ Authorization = "Bearer $token" }

Write-Host "`n1.5. Setting up a new Capture Code as Admin..."
$adminPayload = @{ Username = "admin"; Password = "glazionstudio" } | ConvertTo-Json
$adminToken = (Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/auth/login" -Body $adminPayload -ContentType "application/json").tokens.accessToken
$adminHeaders = @{ Authorization = "Bearer $adminToken" }

$createCodePayload = @{ AssignedUserId = $loginResponse.userId; LabelPrefix = "UploadTest" } | ConvertTo-Json
$null = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/admin/capture-codes" -Body $createCodePayload -ContentType "application/json" -Headers $adminHeaders
Write-Host "Code generated for user!" -ForegroundColor Green
try {
    $contextResponse = Invoke-RestMethod -Method Get -Uri "$baseUrl/api/v2/me/capture-context" -Headers $headers
    $captureCodeId = $contextResponse.codeId
    Write-Host "Active Capture Code ID: $captureCodeId" -ForegroundColor Green
} catch {
    Write-Host "Capture Context failed: $_" -ForegroundColor Red
    $responseStream = $_.Exception.Response.GetResponseStream()
    $reader = New-Object System.IO.StreamReader($responseStream)
    Write-Host $reader.ReadToEnd() -ForegroundColor Red
    exit
}

Write-Host "`n3. Initializing Upload..."
$createUploadPayload = @{
    CaptureCodeId = $captureCodeId
    FileName = "test-image.jpg"
    ContentType = "image/jpeg"
    SizeBytes = 12
    Sha256 = $null
} | ConvertTo-Json

$uploadResponse = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/uploads" -Body $createUploadPayload -ContentType "application/json" -Headers $headers
$uploadId = $uploadResponse.id
Write-Host "Upload Created! ID: $uploadId" -ForegroundColor Green

Write-Host "`n4. Presigning Upload..."
$presignResponse = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/uploads/$uploadId/presign" -Headers $headers -ContentType "application/json"
$uploadUrl = $presignResponse.url
Write-Host "Presigned URL Acquired: $($uploadUrl.Substring(0,50))..." -ForegroundColor Green

Write-Host "`n5. Uploading File to R2..."
$fileBytes = [System.Text.Encoding]::UTF8.GetBytes("Hello World!")
$r2Headers = @{ "Content-Type" = "image/jpeg" }
foreach ($key in $presignResponse.requiredHeaders.Keys) {
    $r2Headers[$key] = $presignResponse.requiredHeaders[$key]
}

Invoke-RestMethod -Method Put -Uri $uploadUrl -Body $fileBytes -Headers $r2Headers -ContentType "image/jpeg"
Write-Host "File successfully uploaded to Cloudflare R2!" -ForegroundColor Green

Write-Host "`n6. Completing Upload in API..."
$completePayload = @{ Sha256 = $null } | ConvertTo-Json
try {
    $completeResponse = Invoke-RestMethod -Method Post -Uri "$baseUrl/api/v2/uploads/$uploadId/complete" -Body $completePayload -ContentType "application/json" -Headers $headers
    Write-Host "Upload Completed! Status: $($completeResponse.status)" -ForegroundColor Green
} catch {
    Write-Host "Complete Upload failed: $_" -ForegroundColor Red
    $responseStream = $_.Exception.Response.GetResponseStream()
    $reader = New-Object System.IO.StreamReader($responseStream)
    Write-Host $reader.ReadToEnd() -ForegroundColor Red
    exit
}

Write-Host "`nUpload flow tested successfully!" -ForegroundColor Cyan
