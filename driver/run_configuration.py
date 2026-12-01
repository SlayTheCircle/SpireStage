"""Shared CLI rules and native-state checks for Standard and Dread runs."""


def add_run_arguments(parser):
    parser.add_argument('--mode', choices=('standard', 'dread'), default='standard')
    parser.add_argument('--ascension', type=int, default=None)


def requested_run(parser, args):
    ascension = args.ascension if args.ascension is not None else (10 if args.mode == 'dread' else 0)
    if not 0 <= ascension <= 10:
        parser.error('--ascension must be 0..10')
    if args.mode == 'dread' and ascension != 10:
        parser.error('dread requires --ascension 10 (or omit --ascension)')
    return {'mode': args.mode, 'ascension': ascension}


def matches_run(observed, expected):
    return isinstance(observed, dict) and all(observed.get(key) == value for key, value in expected.items())
