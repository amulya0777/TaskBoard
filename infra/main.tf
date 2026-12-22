# Creates the Coursework Board on AWS: a DynamoDB table, a VPC, an Elastic Beanstalk environment on one
# t3.micro inside it, and an API Gateway HTTP API in front of it for HTTPS. Written for an AWS Academy
# Learner Lab, which cannot create IAM roles, so it uses the lab's ready-made LabRole and LabInstanceProfile.

terraform {
  required_version = ">= 1.6"
  required_providers {
    aws      = { source = "hashicorp/aws", version = "~> 6.0" }
    archive  = { source = "hashicorp/archive", version = "~> 2.7" }
    external = { source = "hashicorp/external", version = "~> 2.3" }
  }
}

# Keys come from the default AWS CLI profile, which holds the current lab session's keys
provider "aws" {
  region = "us-east-1" # the lab only allows us-east-1 and us-west-2
}

resource "aws_dynamodb_table" "cards" {
  name         = "TaskBoardCards" # the name CardStore.cs uses
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }
}

# The service's own network: one public subnet, so the instance is reachable without a load balancer or a
# NAT gateway, both of which are charged by the hour. VPCs, subnets, route tables and gateway endpoints are free.
data "aws_availability_zones" "available" {
  state = "available"
}

resource "aws_vpc" "board" {
  cidr_block           = "10.0.0.0/16"
  enable_dns_support   = true
  enable_dns_hostnames = true
  tags                 = { Name = "coursework-board" }
}

resource "aws_internet_gateway" "board" {
  vpc_id = aws_vpc.board.id
  tags   = { Name = "coursework-board" }
}

resource "aws_subnet" "public" {
  vpc_id                  = aws_vpc.board.id
  cidr_block              = "10.0.1.0/24"
  availability_zone       = data.aws_availability_zones.available.names[0]
  map_public_ip_on_launch = true
  tags                    = { Name = "coursework-board-public" }
}

resource "aws_route_table" "public" {
  vpc_id = aws_vpc.board.id
  tags   = { Name = "coursework-board-public" }

  route {
    cidr_block = "0.0.0.0/0"
    gateway_id = aws_internet_gateway.board.id
  }
}

resource "aws_route_table_association" "public" {
  subnet_id      = aws_subnet.public.id
  route_table_id = aws_route_table.public.id
}

# Sends the app's DynamoDB calls over AWS's own network instead of the internet
resource "aws_vpc_endpoint" "dynamodb" {
  vpc_id            = aws_vpc.board.id
  service_name      = "com.amazonaws.us-east-1.dynamodb"
  vpc_endpoint_type = "Gateway"
  route_table_ids   = [aws_route_table.public.id]
  tags              = { Name = "coursework-board-dynamodb" }
}

# The app, as published by `dotnet publish TaskBoard.Api -c Release -o site`
data "archive_file" "site" {
  type        = "zip"
  source_dir  = "${path.module}/../site"
  output_path = "${path.module}/build/task-board.zip"
}

# Beanstalk's own storage bucket, created on first use. A Terraform-made bucket fails in the lab, which
# blocks one of the bucket settings Terraform reads back. Needs the AWS CLI.
data "external" "beanstalk_bucket" {
  program = ["aws", "elasticbeanstalk", "create-storage-location", "--region", "us-east-1", "--output", "json"]
}

resource "aws_s3_object" "bundle" {
  bucket = data.external.beanstalk_bucket.result.S3Bucket
  key    = "task-board-${data.archive_file.site.output_md5}.zip"
  source = data.archive_file.site.output_path
}

resource "aws_elastic_beanstalk_application" "board" {
  name = "coursework-board"
}

resource "aws_elastic_beanstalk_application_version" "build" {
  name        = "build-${substr(data.archive_file.site.output_md5, 0, 8)}"
  application = aws_elastic_beanstalk_application.board.name
  bucket      = aws_s3_object.bundle.bucket
  key         = aws_s3_object.bundle.key
}

data "aws_elastic_beanstalk_solution_stack" "dotnet" {
  most_recent = true
  name_regex  = "^64bit Amazon Linux 2023 v[0-9.]+ running \\.NET 11$"
}

resource "aws_elastic_beanstalk_environment" "board" {
  name                = "coursework-board-env"
  application         = aws_elastic_beanstalk_application.board.name
  solution_stack_name = data.aws_elastic_beanstalk_solution_stack.dotnet.name
  version_label       = aws_elastic_beanstalk_application_version.build.name
  # The instance needs its internet route before it starts, to download the platform and the app
  depends_on = [aws_dynamodb_table.cards, aws_route_table_association.public, aws_vpc_endpoint.dynamodb]

  dynamic "setting" {
    for_each = {
      "aws:elasticbeanstalk:environment/EnvironmentType"        = "SingleInstance" # no load balancer to pay for
      "aws:elasticbeanstalk:environment/ServiceRole"            = "LabRole"
      "aws:autoscaling:launchconfiguration/IamInstanceProfile"  = "LabInstanceProfile"
      "aws:autoscaling:launchconfiguration/DisableIMDSv1"       = "true" # also makes Beanstalk use a launch template
      "aws:ec2:instances/InstanceTypes"                         = "t3.micro"
      "aws:elasticbeanstalk:application:environment/AWS_REGION" = "us-east-1"
      "aws:ec2:vpc/VPCId"                                       = aws_vpc.board.id
      "aws:ec2:vpc/Subnets"                                     = aws_subnet.public.id
      "aws:ec2:vpc/AssociatePublicIpAddress"                    = "true"
    }
    content {
      namespace = split("/", setting.key)[0]
      name      = split("/", setting.key)[1]
      value     = setting.value
    }
  }
}

# API Gateway gives the API an HTTPS address, which the GitHub Pages frontend needs: browsers block an
# HTTPS page from calling a plain HTTP API. It also answers the browser's CORS checks for that page.
# (CloudFront would do the HTTPS part too, but the lab does not allow it.)
resource "aws_apigatewayv2_api" "board" {
  name          = "coursework-board"
  protocol_type = "HTTP"

  cors_configuration {
    allow_origins = ["https://amulya0777.github.io"]
    allow_methods = ["GET", "POST", "PUT", "DELETE"]
    allow_headers = ["content-type"]
    max_age       = 3600
  }
}

resource "aws_apigatewayv2_integration" "beanstalk" {
  api_id             = aws_apigatewayv2_api.board.id
  integration_type   = "HTTP_PROXY"
  integration_method = "ANY"
  integration_uri    = "http://${aws_elastic_beanstalk_environment.board.cname}/{proxy}"
}

# One route per method the API uses. An ANY route would also pass the browser's OPTIONS check to the app,
# which answers 405; without one, API Gateway answers that check itself.
resource "aws_apigatewayv2_route" "api" {
  for_each  = toset(["GET", "POST", "PUT", "DELETE"])
  api_id    = aws_apigatewayv2_api.board.id
  route_key = "${each.key} /{proxy+}"
  target    = "integrations/${aws_apigatewayv2_integration.beanstalk.id}"
}

resource "aws_apigatewayv2_stage" "live" {
  api_id      = aws_apigatewayv2_api.board.id
  name        = "$default"
  auto_deploy = true
}

output "api_url" {
  description = "HTTPS address of the API, for the GitHub Pages frontend"
  value       = trimsuffix(aws_apigatewayv2_stage.live.invoke_url, "/")
}

output "beanstalk_url" {
  description = "Plain HTTP address of the Beanstalk environment, which also serves the page"
  value       = "http://${aws_elastic_beanstalk_environment.board.cname}"
}
