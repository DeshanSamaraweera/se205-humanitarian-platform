# Shortage scenario: three requests need the same scarce stock.
# Each needs 50 medical kits (200 people), but only 120 kits exist, so something has to give.
# The Medium request is allocated FIRST on purpose: stock is kept back for the two more urgent ones.
# Run it once on a fresh database, with the API running (Development).
param([string]$Api = 'http://localhost:5080')
$ErrorActionPreference = 'Stop'
$password = 'Demo@2026!'

function Login($email) {
  $body = @{ email = $email; password = $password } | ConvertTo-Json
  (Invoke-RestMethod -Method Post -Uri "$Api/api/auth/login" -ContentType 'application/json' -Body $body).accessToken
}

function Call($method, $path, $token, $body) {
  $p = @{ Method = $method; Uri = "$Api$path"; Headers = @{ Authorization = "Bearer $token" } }
  if ($body) { $p.Body = ($body | ConvertTo-Json -Depth 6); $p.ContentType = 'application/json' }
  Invoke-RestMethod @p
}

function Allocate($level, $id, $token) {
  $plan = Call Get "/api/requests/$id/allocation" $token
  $planned = @($plan.lines)
  if ($planned.Count -eq 0) {
    Write-Host ("   {0,-8} nothing can be allocated right now. {1}" -f $level, $plan.rationale)
    return
  }
  Write-Host ("   {0,-8} proposal: {1} of {2} needed. {3}" -f $level, (($planned | ForEach-Object { $_.quantity }) -join ' + '), $plan.need.quantity, $plan.rationale)
  $lines = @($planned | ForEach-Object { @{ inventoryId = $_.inventoryId; quantity = $_.quantity } })
  $result = Call Post "/api/requests/$id/allocation" $token @{ lines = $lines }
  Write-Host ("   {0,-8} -> status {1}, still needs {2}" -f $level, $result.status, $result.need.remaining)
}

$citizen = Login 'affected@demo.local'
$coordinator = Login 'coordinator@demo.local'

Write-Host '1. Three requests, each needing 50 medical kits, with different urgency'
$specs = @(
  @{ level = 'Medium';   text = 'The east camp clinic needs medical supplies for 200 people.' },
  @{ level = 'High';     text = 'The harbour district shelter needs medical supplies for 200 people.' },
  @{ level = 'Critical'; text = 'The hospital annex needs medical supplies for 200 people.' }
)
$ids = @{}
foreach ($spec in $specs) {
  $created = Call Post '/api/requests' $citizen @{ category = 'Medicine'; declaredUrgency = $spec.level; description = $spec.text; peopleAffected = 200 }
  $ids[$spec.level] = $created.id
}

Write-Host '2. Waiting for the background assessment'
$found = @()
for ($i = 0; $i -lt 15; $i++) {
  Start-Sleep -Seconds 2
  $queue = Call Get '/api/requests/review-queue' $coordinator
  $found = @($queue | Where-Object { $ids.Values -contains $_.requestId })
  if ($found.Count -eq 3) { break }
}
if ($found.Count -ne 3) { throw 'The requests were not assessed in time. Is the API running?' }

Write-Host '3. The coordinator approves all three'
foreach ($item in $found) {
  Call Post "/api/recommendations/$($item.recommendationId)/decision" $coordinator @{ action = 'Approved' } | Out-Null
}

Write-Host '4. Allocation. Medium goes first, so it gets only what is left after stock is kept for the others'
Allocate 'Medium' $ids['Medium'] $coordinator
Allocate 'Critical' $ids['Critical'] $coordinator
Allocate 'High' $ids['High'] $coordinator

Write-Host 'Done. The audit log and the review queue show everything that happened.'
