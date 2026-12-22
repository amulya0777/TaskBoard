# Creates the Coursework Board's DynamoDB table on AWS. Written for an AWS Academy Learner Lab.

terraform {
  required_version = ">= 1.6"
  required_providers {
    aws = { source = "hashicorp/aws", version = "~> 6.0" }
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
