# Dapr Resiliency and Durable Execution

This repo contains Dapr applications to demonstrate Dapr resiliency policies and durable execution with Dapr workflow.

> Running the demos with Demo Time in this repo is recommended since this gives more context about:
>
> - failure and distributed computing challenges
> - what durable execution is
> - how the Dapr Workflow implements durable execution
> - the way Dapr provides resiliency

## Table of Contents

- [Prequisites](#1---prerequisites)
- [Run the Durable Execution & Workflow demo with Demo Time](#3---run-the-durable-execution--workflow-demo-with-demo-time)
- [Run the Resiliency demo with Demo Time](#4---run-the-resiliency-demo-with-demo-time)
- [Inspect the apps with the Dapr Dev Dashboard](#inspect-the-apps-with-the-dapr-dev-dashboard)
- [Dapr Reliability Advisor in Conductor Free](#5---dapr-reliability-advisor-in-conductor-free)
- [Dapr Workflow Composer](#6---dapr-workflow-composer)
- [Resources](#7---resources)

## 1 - Prerequisites

You can choose to run the demos locally, which requires that you install the required dependencies yourself. Or you use the provided devcontainer that contains all required dependencies.

### 1a - Run locally without the devcontainer

Ensure you have these installed on your machine:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Dapr CLI](https://docs.dapr.io/getting-started/install-dapr-cli/) v1.19.1 or higher, with Dapr runtime 1.19.2.
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [VSCode](https://code.visualstudio.com/) - Although other IDEs can be used to view the code, some VSCode specific extensions are used (such as [DemoTime](https://marketplace.visualstudio.com/items?itemName=eliostruyf.vscode-demo-time)) to help guide you through the codebase.

If you already initialized an older Dapr version (for example 1.16 from an earlier demo), remove it first:

```bash
dapr uninstall
```

Initialize Dapr with the runtime version these demos are tested with (Docker needs to be running):

```bash
dapr init --runtime-version 1.19.2
```

Check the versions. The output should show `Runtime version: 1.19.2`:

```bash
dapr --version
```

### 1b - Run with the devcontainer

Ensure you have these installed on your machine:

- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [VSCode](https://code.visualstudio.com/) - Although other IDEs can be used to view the code, some VSCode specific extensions are used (such as [Demo Time](https://marketplace.visualstudio.com/items?itemName=eliostruyf.vscode-demo-time)) to help guide you through the codebase.
- [Dev Containers Extension](https://marketplace.visualstudio.com/items?itemName=ms-vscode-remote.remote-containers) to run the devcontainer in VS Code.

The devcontainer configuration is using a .NET 10 image and includes the Dapr CLI and the required VS Code extensions. It runs `dapr init --runtime-version 1.19.2` when the container is created.

### 2 - Clone the repo

Clone the [dapr-resiliency-and-durable-execution repo](https://github.com/diagrid-labs/dapr-resiliency-and-durable-execution) to your local machine.

Open the cloned repo in VSCode and accept the suggested VSCode extensions or choose to open the repo in the devcontainer.

## 3 - Run the Durable Execution & Workflow demo with Demo Time

The WorkflowDemo consists of two applications; a WorkflowApp, a ShippingApp, and a state store.

![Workflow Demo](./images/workflow-shipping-v1.png)

The workflow simulates an order validation process that involves checking and updating the inventory, retrieving shipping costs, and registering the shipment with the cheapest shipment provider:

![Order Validation Workflow](./images/order-validation-workflow-v1.png)

Using the Demo Time panel in the VSCode explorer, start the *3 - Durable Execution & Workflow* demo:

![Demo Time](./images/demo-time.png)

## 4 - Run the Resiliency demo with Demo Time

The ResiliencyDemo consists of two applications, ValidationService and ProfileService, and a state store.

```mermaid
graph LR
    A{{ValidationService}}
    B{{ProfileService}}
    State[(KV Store)]
    A --HTTP--> B
    B --> State
```

Using the Demo Time panel in the VSCode explorer, start the *4 - Dapr Resiliency* demo:

![Demo Time](./images/demo-time.png)

## Inspect the apps with the Dapr Dev Dashboard

The [Dapr Dev Dashboard](https://github.com/diagridio/dev-dashboard) is a local dev tool that shows the Dapr apps running on your machine. Look at the `validation` and `profile` apps and their resiliency policies in the Resiliency demo, and the `workflow-app` and `shipping-app` with the workflow instance and its activities in the Workflow demo.

Install it on macOS or Linux:

```sh
curl -sSL https://raw.githubusercontent.com/diagridio/dev-dashboard/main/scripts/install.sh | sh
```

Or on Windows (PowerShell):

```powershell
iwr -useb https://raw.githubusercontent.com/diagridio/dev-dashboard/main/scripts/install.ps1 | iex
```

Start it while the demo is running:

```sh
diagrid-dev-dashboard
```

It opens your browser at `http://localhost:9090`.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/diagridio/dev-dashboard/main/docs/images/resiliency-dark.png">
  <img alt="Dapr Dev Dashboard: resiliency" src="https://raw.githubusercontent.com/diagridio/dev-dashboard/main/docs/images/resiliency-light.png">
</picture>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/diagridio/dev-dashboard/main/docs/images/workflow-detail-dark.png">
  <img alt="Dapr Dev Dashboard: workflow detail" src="https://raw.githubusercontent.com/diagridio/dev-dashboard/main/docs/images/workflow-detail-light.png">
</picture>


## 5 - Dapr Reliability Advisor in Conductor Free

[Diagrid Conductor Free](https://www.diagrid.io/conductor) is a free tool developers can use to visualize, troubleshoot, and optimize Dapr workloads on Kubernetes. It includes an Advisor that provides recommendations on how to improve the reliability of your Dapr applications.

![Conductor Advisor](./images/conductor1.png)

![Reliability details](./images/conductor2.png)

## 6 - Dapr Workflow Composer

Try the [Dapr Workflow Composer](https://workflows.diagrid.io/), a free tool where you can upload a workflow image, or draw one in the browser, and scaffold a complete workflow application.

![Dapr Workflow Composer](./images/dapr-workflow-composer.png)

## 7 - Resources

- [New to Dapr Workflow? Try this free Dapr University track](https://diagrid.io/dapr-university)
- [Diagrid blog: An in-depth guide to Dapr workflow patterns in .NET](https://www.diagrid.io/blog/in-depth-guide-to-dapr-workflow-patterns)
- [Diagrid Conductor Free](https://www.diagrid.io/conductor)
- [Dapr Docs: Workflow](https://docs.dapr.io/developing-applications/building-blocks/workflow/workflow-overview/)
- [Dapr Docs: Resiliency](https://docs.dapr.io/operations/resiliency/)