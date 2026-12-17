# One entry point for humans, CI, git hooks and Claude. Replace the TODO commands per project.
.PHONY: setup lint test check run

setup:            ## install git hooks + dependencies
	git config core.hooksPath .githooks
	@echo "TODO: install dependencies (npm ci / uv sync / go mod download)"

lint:             ## static checks
	@echo "TODO: lint (eslint . / ruff check . / go vet ./...)"

test:             ## fast tests
	@echo "TODO: test (npm test / pytest -q / go test ./...)"

check: lint test  ## what pre-commit and CI run

run:              ## start the app locally
	@echo "TODO: run"
