# One entry point for humans, CI, git hooks and Claude. Everything runs in Docker; no local .NET needed.
.PHONY: setup lint test check run seed down

COMPOSE := HOST_UID=$(shell id -u) HOST_GID=$(shell id -g) docker compose
SDK     := $(COMPOSE) run --rm sdk
SLN     := backend/BrightPath.slnx

setup:            ## install git hooks + restore dependencies
	git config core.hooksPath .githooks
	$(COMPOSE) run --rm --no-deps sdk dotnet restore $(SLN)
	$(COMPOSE) run --rm node npm ci

lint:             ## formatting and analyzers (backend + frontend)
	$(COMPOSE) run --rm --no-deps sdk dotnet format $(SLN) --verify-no-changes
	$(COMPOSE) run --rm node sh -c '[ -d node_modules ] || npm ci; npm run lint && npm run typecheck'

test:             ## tests against a throwaway Postgres (db-test)
	$(SDK) dotnet test $(SLN)

check: lint test  ## what pre-commit and CI run

run:              ## start db + api on http://localhost:8080
	$(COMPOSE) up --build

seed:             ## reset the database and reload the export, printing the report
	$(COMPOSE) run --rm --build api seed

down:             ## stop everything, including the dev services
	$(COMPOSE) --profile dev down
