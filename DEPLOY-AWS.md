# Deploying to AWS (ECS Fargate + RDS)

It's tempting to treat AWS deployment as one big command, but it's really four separate concerns: a container registry, a database, a task that runs the container, and a load balancer that health checks it. This doc walks each one with real CLI steps. Everything assumes `us-east-1`, so change the region if you need to.

Prerequisites: the AWS CLI v2 authenticated as a user with ECR, ECS, RDS, IAM, and EC2 permissions, plus Docker running locally.

## 1. Push the image to ECR

```bash
AWS_ACCOUNT=$(aws sts get-caller-identity --query Account --output text)
REGION=us-east-1
ECR=$AWS_ACCOUNT.dkr.ecr.$REGION.amazonaws.com

aws ecr create-repository --repository-name billing-api --region $REGION
aws ecr get-login-password --region $REGION | docker login --username AWS --password-stdin $ECR

docker build --platform linux/amd64 -t $ECR/billing-api:v1 .
docker push $ECR/billing-api:v1
```

Note the `--platform linux/amd64` flag. Images built on an Apple Silicon Mac default to arm64 and the task will crash loop on x86 Fargate unless you build for the right architecture or pick arm64 in the task definition.

## 2. Create the database

The app uses SQLite locally, which is fine for a laptop but wrong for Fargate because container storage is ephemeral. In production you point EF Core at a real database. RDS PostgreSQL is the cheapest sensible option, and switching providers is a one line change in `Program.cs` plus the `Npgsql.EntityFrameworkCore.PostgreSQL` package.

```bash
aws rds create-db-instance \
  --db-instance-identifier billing-db \
  --db-instance-class db.t4g.micro \
  --engine postgres \
  --engine-version 16.3 \
  --master-username billing_admin \
  --master-user-password "$(openssl rand -base64 24)" \
  --allocated-storage 20 \
  --no-publicly-accessible \
  --region $REGION

aws rds wait db-instance-available --db-instance-identifier billing-db
aws rds describe-db-instances --db-instance-identifier billing-db \
  --query 'DBInstances[0].Endpoint.Address' --output text
```

Keep the generated password out of your shell history and put it straight into Secrets Manager, which is the next step.

## 3. Secrets handling

Never bake the connection string into the image or the task definition JSON. Store it once and let ECS inject it.

```bash
aws secretsmanager create-secret \
  --name billing/connection-string \
  --secret-string "Host=<rds-endpoint>;Database=billing;Username=billing_admin;Password=<password>" \
  --region $REGION
```

In the task definition below, the secret arrives as the environment variable `ConnectionStrings__Billing`. The double underscore is how ASP.NET Core maps environment variables onto the `ConnectionStrings:Billing` config key, so the app picks it up with zero code changes.

## 4. Cluster, task definition, service

```bash
aws ecs create-cluster --cluster-name billing-cluster --region $REGION
```

Save this as `taskdef.json`, filling in your account id and secret ARN:

```json
{
  "family": "billing-api",
  "networkMode": "awsvpc",
  "requiresCompatibilities": ["FARGATE"],
  "cpu": "256",
  "memory": "512",
  "executionRoleArn": "arn:aws:iam::<account>:role/ecsTaskExecutionRole",
  "containerDefinitions": [
    {
      "name": "billing-api",
      "image": "<account>.dkr.ecr.us-east-1.amazonaws.com/billing-api:v1",
      "portMappings": [{ "containerPort": 8080, "protocol": "tcp" }],
      "environment": [
        { "name": "ASPNETCORE_ENVIRONMENT", "value": "Production" }
      ],
      "secrets": [
        {
          "name": "ConnectionStrings__Billing",
          "valueFrom": "arn:aws:secretsmanager:us-east-1:<account>:secret:billing/connection-string"
        }
      ],
      "logConfiguration": {
        "logDriver": "awslogs",
        "options": {
          "awslogs-group": "/ecs/billing-api",
          "awslogs-region": "us-east-1",
          "awslogs-stream-prefix": "api",
          "awslogs-create-group": "true"
        }
      }
    }
  ]
}
```

The execution role needs `secretsmanager:GetSecretValue` on that secret ARN, and if you don't already have `ecsTaskExecutionRole`, create it from the AWS managed `AmazonECSTaskExecutionRolePolicy`.

```bash
aws ecs register-task-definition --cli-input-json file://taskdef.json --region $REGION
```

## 5. Load balancer and health checks

The app exposes `GET /health`, which also probes the database through the EF Core health check, so wire the target group to it and the load balancer will only route to tasks that can actually reach the database.

```bash
aws elbv2 create-target-group \
  --name billing-tg --protocol HTTP --port 8080 \
  --vpc-id <vpc-id> --target-type ip \
  --health-check-path /health \
  --health-check-interval-seconds 30 \
  --healthy-threshold-count 2 \
  --unhealthy-threshold-count 3
```

Create an ALB and listener pointing at that target group, then create the service:

```bash
aws ecs create-service \
  --cluster billing-cluster \
  --service-name billing-api \
  --task-definition billing-api \
  --desired-count 2 \
  --launch-type FARGATE \
  --network-configuration "awsvpcConfiguration={subnets=[<subnet-a>,<subnet-b>],securityGroups=[<sg-id>],assignPublicIp=DISABLED}" \
  --load-balancers "targetGroupArn=<tg-arn>,containerName=billing-api,containerPort=8080" \
  --region $REGION
```

Security group rules: the ALB accepts 443 from the internet, the task security group accepts 8080 only from the ALB, and the RDS security group accepts 5432 only from the task security group. Three groups, one direction of trust.

## 6. Rolling out a new version

```bash
docker build --platform linux/amd64 -t $ECR/billing-api:v2 .
docker push $ECR/billing-api:v2
# update the image tag in taskdef.json, then:
aws ecs register-task-definition --cli-input-json file://taskdef.json
aws ecs update-service --cluster billing-cluster --service billing-api \
  --task-definition billing-api --force-new-deployment
```

ECS drains old tasks only after new ones pass the `/health` check, so a bad build never takes traffic. The commented `deploy-aws` job in `.github/workflows/ci.yml` automates exactly these steps once you add `AWS_ACCESS_KEY_ID` and `AWS_SECRET_ACCESS_KEY` as repo secrets.
