# Runs the board on this PC at http://localhost:5055 with a local copy of DynamoDB. Never contacts AWS.
# Needs Java 17 or newer. If something already answers on port 8000, such as the Docker image, that is used instead.
$ErrorActionPreference = 'Stop'
$folder = Join-Path $PSScriptRoot '.dynamodb-local'

function Test-Database {
    $client = New-Object Net.Sockets.TcpClient
    try { $client.Connect('localhost', 8000); $true } catch { $false } finally { $client.Dispose() }
}

function Invoke-Database($Action, $Body) {
    # DynamoDB Local wants a signature header but does not check it
    $headers = @{
        'X-Amz-Target'  = "DynamoDB_20120810.$Action"
        'Authorization' = 'AWS4-HMAC-SHA256 Credential=local/20260101/eu-west-2/dynamodb/aws4_request, SignedHeaders=host, Signature=local'
    }
    Invoke-RestMethod http://localhost:8000 -Method Post -Headers $headers -ContentType 'application/x-amz-json-1.0' -Body $Body
}

$database = $null
try {
    if (-not (Test-Database)) {
        New-Item -ItemType Directory -Force "$folder\data" | Out-Null
        $database = Start-Process java -PassThru -WindowStyle Hidden -WorkingDirectory $folder -ArgumentList @(
            '-Djava.library.path=lib', '-cp', 'lib/*', 'com.amazonaws.services.dynamodbv2.local.main.ServerRunner',
            '-sharedDb', '-dbPath', 'data', '-port', '8000')
        for ($try = 0; -not (Test-Database); $try++) {
            if ($database.HasExited -or $try -ge 60) { throw "DynamoDB Local did not start. Is $folder\lib there?" }
            Start-Sleep -Milliseconds 500
        }
    }
    if ((Invoke-Database ListTables '{}').TableNames -notcontains 'TaskBoardCards') {
        Invoke-Database CreateTable '{"TableName":"TaskBoardCards","BillingMode":"PAY_PER_REQUEST","AttributeDefinitions":[{"AttributeName":"id","AttributeType":"S"}],"KeySchema":[{"AttributeName":"id","KeyType":"HASH"}]}' | Out-Null
    }
    dotnet run --project "$PSScriptRoot\TaskBoard.Api"
}
finally {
    if ($database -and -not $database.HasExited) { Stop-Process -Id $database.Id }
}
