"""Run Starling's read-only restore, build, test, and analyzer checks."""
import argparse
import json
import os
from pathlib import Path
import re
import subprocess
import tempfile
import xml.etree.ElementTree as ET

from audit import restored_projects

ROOT = Path(__file__).resolve().parents[1]
INVENTORY = json.loads((ROOT / 'eng/package-inventory.json').read_text())
COVERAGE = INVENTORY['coverage']


def version_arguments(explicit=None):
    """Use a consistent verification version without editing stable metadata."""
    versions = {value for value in [explicit, *(os.environ.get(name) for name in
                ('INTERNAL_VERSION', 'PUBLIC_VERSION', 'PACKAGE_VERSION'))] if value}
    if len(versions) > 1:
        raise ValueError('Conflicting verification versions.')
    if not versions:
        return []
    version = versions.pop()
    if not re.fullmatch(r'(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?', version):
        raise ValueError('Invalid verification version.')
    return [f'-p:Version={version}', f'-p:PackageVersion={version}',
            '-p:ContinuousIntegrationBuild=true']


def run(command, extra_environment=None):
    """Run fixed argv without passing publication or agent credentials."""
    environment = dict(os.environ)
    for name in list(environment):
        if name in ('GH_TOKEN', 'GITHUB_TOKEN', 'NUGET_API_KEY') or name.endswith('_A2A_TOKEN'):
            environment.pop(name)
    environment.update(extra_environment or {})
    print('+ ' + ' '.join(command), flush=True)
    subprocess.run(command, cwd=ROOT, env=environment, check=True)


def test_once(project, framework, version, *arguments):
    temporary_root = ROOT / 'artifacts/test-tmp'
    temporary_root.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='starling-vstest-', dir=temporary_root) as temporary:
        run(['dotnet', 'test', project, '-c', 'Release', '--no-build', '--no-restore',
             '--framework', framework, '-m:1', '-nr:false', *arguments, *version],
            {'VSTEST_ARTIFACTS_DIRECTORY': temporary, 'TMPDIR': temporary})


def verify_test_results(report):
    counters = ET.parse(report).find('./{*}ResultSummary/{*}Counters')
    if counters is None:
        raise ValueError('A complete TRX result is required.')
    total = int(counters.attrib['total'])
    if total <= 0 or int(counters.attrib['passed']) != total:
        raise ValueError('Every discovered test must execute and pass.')


def verify_coverage(output, module):
    reports = list(output.glob('coverage*.cobertura.xml'))
    if len(reports) != 1:
        raise ValueError('Exactly one fresh Cobertura report is required.')
    report = ET.parse(reports[0]).getroot()
    packages = report.findall('./packages/package')
    if report.tag != 'coverage' or [item.get('name') for item in packages] != [module]:
        raise ValueError('Coverage evidence must contain exactly the selected library assembly.')
    counts = {}
    for kind in ('lines', 'branches'):
        covered = int(report.attrib[kind + '-covered'])
        total = int(report.attrib[kind + '-valid'])
        if total <= 0 or covered != total:
            raise ValueError(f'{module} must have 100% {kind} coverage with a nonempty denominator.')
        counts[kind] = {'covered': covered, 'total': total}
    reports[0].rename(output / 'coverage.cobertura.xml')
    return report, counts


def write_controller_coverage(reports, output):
    """Combine validated module reports on the first framework for the shared profile."""
    totals = {f'{kind}-{count}': str(sum(int(report.attrib[f'{kind}-{count}']) for report in reports))
              for kind in ('lines', 'branches') for count in ('covered', 'valid')}
    combined = ET.Element('coverage', {'line-rate': '1', 'branch-rate': '1',
                                        'version': reports[0].attrib['version'],
                                        'timestamp': reports[0].attrib['timestamp'], **totals})
    sources = ET.SubElement(combined, 'sources')
    packages = ET.SubElement(combined, 'packages')
    for report in reports:
        sources.extend(report.findall('./sources/source'))
        packages.extend(report.findall('./packages/package'))
    ET.ElementTree(combined).write(output, encoding='utf-8', xml_declaration=True)


def test(version):
    results = ROOT / 'artifacts/test-results'
    coverage = ROOT / 'artifacts/coverage'
    if any(path.exists() for path in (results, coverage)):
        raise ValueError('Fresh test and coverage evidence is required.')
    results.mkdir(parents=True)
    scope = restored_projects()
    failures = []
    for project in INVENTORY['testProjects']:
        for framework in sorted(scope[str(ROOT / project)]):
            filename = f'{Path(project).stem}-{framework}.trx'
            try:
                test_once(project, framework, version, '--logger', f'trx;LogFileName={filename}',
                          '--results-directory', str(results))
                verify_test_results(results / filename)
            except (subprocess.CalledProcessError, ValueError, OSError, ET.ParseError, KeyError) as error:
                failures.append(f'{project} ({framework}): {error}')

    gate_frameworks = INVENTORY['verificationFrameworks']
    representative = []
    measured = {}
    for entry in COVERAGE['modules']:
        assembly = entry['assembly']
        measured[assembly] = {}
        for framework in gate_frameworks:
            output = coverage / assembly / framework
            output.mkdir(parents=True)
            try:
                test_once(entry['testProject'], framework, version, '-p:CollectCoverage=true',
                          f'-p:CoverletOutput={output}/', '-p:CoverletOutputFormat=cobertura',
                          f'-p:Include=[{assembly}]*', f'-p:Threshold={COVERAGE["lineMinimum"]}',
                          '-p:ThresholdType=line%2cbranch', f'-p:ThresholdStat={COVERAGE["thresholdStat"]}')
                report, counts = verify_coverage(output, assembly)
                measured[assembly][framework] = counts
                if framework == gate_frameworks[0]:
                    representative.append(report)
            except (subprocess.CalledProcessError, ValueError, OSError, ET.ParseError, KeyError) as error:
                failures.append(f'{assembly} coverage ({framework}): {error}')

    (coverage / 'summary.json').write_text(json.dumps(measured, indent=2) + '\n')
    if not all(set(counts) == set(gate_frameworks) for counts in measured.values()):
        failures.append('Coverage evidence must include every shipping module and original framework.')
    else:
        write_controller_coverage(representative, ROOT / COVERAGE['report'])
    if failures:
        raise ValueError('\n'.join(failures))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('stage', choices=['restore', 'build', 'test', 'analyzers'])
    parser.add_argument('--version', help='Verification-only build version.')
    args = parser.parse_args()
    version = version_arguments(args.version)
    if args.stage == 'restore':
        run(['dotnet', 'restore', 'Starling.sln', '-p:NuGetAudit=true', '-p:NuGetAuditMode=all',
             '-p:NuGetAuditLevel=low', '-p:TreatWarningsAsErrors=true', '-m:1', '-nr:false', *version])
    elif args.stage == 'test':
        test(version)
    else:
        analyzer_options = ['--no-incremental', '-p:RunAnalyzers=true', '-p:RunAnalyzersDuringBuild=true',
                            '-p:TreatWarningsAsErrors=true'] if args.stage == 'analyzers' else []
        run(['dotnet', 'build', 'Starling.sln', '-c', 'Release', '--no-restore', '-m:1', '-nr:false',
             *analyzer_options, *version])


if __name__ == '__main__':
    main()
