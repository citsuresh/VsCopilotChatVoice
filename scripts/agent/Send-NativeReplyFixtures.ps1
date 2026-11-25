# Purpose: send controlled supplied replies to one verified native Exp conversation.
# Parameters: TargetProcessId, ExpectedInstanceId, HarnessPath, ReaderPath, Replies,
# InterReplyDelayMilliseconds. Replies contain replyId, detailed and concise blocks.
# Modifies the native inbox and may cause Reader presentation/external speech; no
# draft, Send, focus, microphone or file changes. Obtain fresh approval for each run.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateRange(1, 2147483647)]
    [int]$TargetProcessId,

    [Parameter(Mandatory = $true)]
    [guid]$ExpectedInstanceId,

    [Parameter(Mandatory = $true)]
    [string]$HarnessPath,

    [Parameter(Mandatory = $true)]
    [string]$ReaderPath,

    [Parameter(Mandatory = $true)]
    [ValidateCount(1, 64)]
    [hashtable[]]$Replies,

    [ValidateRange(0, 60000)]
    [int]$InterReplyDelayMilliseconds = 0
)

$ErrorActionPreference = 'Stop'
foreach ($path in @($HarnessPath, $ReaderPath)) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required executable does not exist: $path"
    }
}
foreach ($reply in $Replies) {
    if (!$reply.ContainsKey('replyId') -or
        [string]::IsNullOrWhiteSpace($reply.replyId) -or
        !$reply.ContainsKey('detailed') -or !$reply.ContainsKey('concise')) {
        throw 'Each fixture requires replyId, detailed and concise keys.'
    }
}

$origin = $null
for ($index = 0; $index -lt $Replies.Count; $index++) {
    if ($index -gt 0 -and $InterReplyDelayMilliseconds -gt 0) {
        Start-Sleep -Milliseconds $InterReplyDelayMilliseconds
    }
    $json = & $HarnessPath --metadata-inspect $TargetProcessId $ExpectedInstanceId.ToString()
    if ($LASTEXITCODE -ne 0) {
        throw 'Metadata inspection failed; remaining admissions aborted without retry.'
    }
    $metadata = $json | ConvertFrom-Json
    if ($metadata.code -ne 'Ok' -or
        $metadata.instanceId -ne $ExpectedInstanceId.ToString() -or
        $metadata.targets.Count -ne 1) {
        throw 'Fixtures require the expected instance and one current target.'
    }
    $target = $metadata.targets[0]
    if ($target.status -ne 'Observed' -or $target.trusted -ne $true -or
        $target.responding -ne $false -or $target.readOnly -ne $false -or
        $target.transcript -ne $false) {
        throw 'Target is not eligible for controlled supplied replies.'
    }
    $tuple = @($metadata.instanceId, $target.sessionId, $target.clientId, $target.epoch) -join '|'
    if ($null -eq $origin) {
        $origin = $tuple
    } elseif ($tuple -ne $origin) {
        throw 'Conversation changed; remaining admissions aborted without retry.'
    }

    $reply = $Replies[$index]
    $request = @{
        version = 1
        requestId = [guid]::NewGuid().ToString()
        clientPid = $PID
        instanceId = $metadata.instanceId
        sessionId = $target.sessionId
        clientId = $target.clientId
        epoch = $target.epoch
        replyId = $reply.replyId
        completed = $true
        detailed = $reply.detailed
        concise = $reply.concise
    }
    Write-Output ('Controlled admission {0}/{1}' -f ($index + 1), $Replies.Count)
    $request | ConvertTo-Json -Depth 8 -Compress |
        & $ReaderPath --deliver-native-reply $TargetProcessId
    if ($LASTEXITCODE -ne 0) {
        throw 'Admission failed or is uncertain; remaining admissions aborted without retry.'
    }
}