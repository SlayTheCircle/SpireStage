# Sourced by maintenance commands after changing to the checkout root.
load_spirestage_env() {
    local key
    local -A inherited=()
    for key in STS2_RUNTIME_DIR STS2_EXECUTABLE STS2_PROJECT_DIR STS2_USERDATA_DIR \
        STS2_HARNESS_PORT STS2_GAME_DATA_DIR GAME_REFS_DIR SPIRESTAGE_STABLE_GAME \
        SPIRESTAGE_BETA_GAME SPIRESTAGE_RITSULIB_DIR SPIRESTAGE_DRIVER_DIR SPIRESTAGE_WHEEL SPIRESTAGE_WINDOWS_PYTHON; do
        if [[ -v "$key" ]]; then inherited[$key]=${!key}; fi
    done
    if [[ -f local_dev/runtime.env ]]; then source local_dev/runtime.env; fi
    if [[ -f .local-dev.env ]]; then source ./.local-dev.env; fi
    for key in "${!inherited[@]}"; do export "$key=${inherited[$key]}"; done
}
load_spirestage_env
unset -f load_spirestage_env
