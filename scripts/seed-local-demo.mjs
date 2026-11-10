// Run against the separate local Compose demo on port 8089.
// Match existing examples by their natural keys so reruns preserve demo edits.
const base = 'http://127.0.0.1:8089/api';
const identity = { 'X-Dev-User': 'Aurora Demo Seeder', 'X-Dev-Roles': 'Admin' };
const workspace = {
  name: 'Demo · Aurora Launch Program',
  key: 'AURORA-DEMO',
  description: 'Fictional program to launch a self-service customer portal across three workstreams.',
  color: '#4669d8'
};
const fieldsOwnedByServer = new Set(['Id', 'WorkspaceId', 'CreatedAt', 'CreatedBy', 'UpdatedAt', 'UpdatedBy', 'IsDeleted']);
const camel = name => name[0].toLowerCase() + name.slice(1);

let workspaceId;
let inserted = 0;
async function api(path, body, scoped = true) {
  const headers = { ...identity };
  if (scoped && workspaceId) headers['X-Workspace-Id'] = workspaceId;
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const response = await fetch(base + path, {
    headers,
    method: body === undefined ? 'GET' : 'POST',
    body: body === undefined ? undefined : JSON.stringify(body),
    signal: AbortSignal.timeout(15000)
  });
  if (!response.ok) throw new Error(`${path} returned ${response.status}: ${await response.text()}`);
  if (body !== undefined) inserted++;
  return response.json();
}

async function seed() {
  const workspaces = await api('/workspaces?includeDeleted=true');
  const existing = workspaces.find(item => item.key === workspace.key);
  if (existing?.isDeleted) throw new Error('Restore the Aurora demo workspace before reseeding.');
  if (existing && existing.name !== workspace.name) throw new Error('The Aurora demo key is already in use.');
  if (!existing && workspaces.some(item => item.name !== 'My First Project')) {
    throw new Error('This port already has workspace data. Seed a dedicated demo instance.');
  }
  workspaceId = (existing ?? await api('/workspaces', workspace)).id;

  const roster = await api('/people?includeInactive=true', undefined, false);
  async function person(displayName, role, area, managerId) {
    const email = displayName.toLowerCase().replaceAll(' ', '.') + '@aurora.example';
    return roster.find(item => item.email === email) ??
      api('/people', { displayName, email, title: role, suggestedArea: area, managerId }, false);
  }

  const sponsor = await person('Elena Solis', 'Program Director', 'Portfolio governance');
  const partner = await person('Mira Chen', 'Delivery Operations Lead', 'Release readiness and support', sponsor.id);
  const streams = [
    {
      name: 'Customer onboarding', owner: 'Avery Reed', role: 'Product Manager',
      outcome: 'Reduce time to first successful setup', metric: 'median setup time',
      baseline: '35', target: '15', current: '21', unit: 'minutes', status: 'OnTrack',
      customer: 'Lumen Atelier', segment: 'Mid-market services', horizon: 'Now',
      problem: 'Workspace admins switch between three tools to invite and orient new users.',
      delivery: 'Release the guided setup checklist', stack: 'Angular · ASP.NET Core', stage: 'Pilot',
      principle: 'Guide users to their first useful outcome', system: 'Onboarding events'
    },
    {
      name: 'Identity and access', owner: 'Jordan Vale', role: 'Engineering Lead',
      outcome: 'Expand secure sign-in to pilot accounts', metric: 'SSO adoption',
      baseline: '20', target: '85', current: '43', unit: '%', status: 'AtRisk',
      customer: 'Northwind Orchard', segment: 'Regulated enterprise', horizon: 'Next',
      problem: 'IT teams need auditable sign-in and automated account provisioning.',
      delivery: 'Roll out enterprise SSO to the pilot cohort', stack: 'OIDC · PostgreSQL', stage: 'Validation',
      principle: 'Keep permissions explicit and auditable', system: 'Account permissions'
    },
    {
      name: 'Portfolio analytics', owner: 'Samira Moss', role: 'Analytics Lead',
      outcome: 'Publish a trusted weekly adoption view', metric: 'weekly report coverage',
      baseline: '30', target: '100', current: '68', unit: '%', status: 'InProgress',
      customer: 'Cobalt Finch Studio', segment: 'Multi-team SaaS', horizon: 'Later',
      problem: 'Leads reconcile inconsistent adoption counts before every program review.',
      delivery: 'Publish the adoption scorecard', stack: 'PostgreSQL · SQL', stage: 'Build',
      principle: 'Give each metric one authoritative definition', system: 'Adoption measures'
    }
  ];

  const metadata = new Map((await api('/registers')).map(item => [item.slug, item]));
  const records = new Map();
  const populated = new Map();
  async function register(slug, key, body) {
    if (!records.has(slug)) {
      const page = await api(`/registers/${slug}?take=100`);
      if (page.total > page.items.length) throw new Error(`Too many rows to safely match demo records in ${slug}.`);
      records.set(slug, page.items);
    }
    const items = records.get(slug);
    let saved = items.find(item => item[key] === body[key]);
    if (!saved) {
      saved = await api(`/registers/${slug}`, body);
      items.push(saved);
    }
    if (!populated.has(slug)) populated.set(slug, []);
    populated.get(slug).push(saved);
    return saved.id;
  }

  const existingOkrs = await api('/okrs');
  const url = 'https://aurora.example';
  for (const [index, stream] of streams.entries()) {
    const { name, outcome, metric, baseline, target, current, unit, status, customer, segment, horizon,
      problem, delivery, stack, stage, principle, system } = stream;
    const { id: ownerId } = await person(stream.owner, stream.role, name, sponsor.id);
    const backupOwnerId = partner.id;
    const order = index + 1;
    const slug = name.toLowerCase().replaceAll(' ', '-');
    const workItem = `${url}/delivery/AUR-${101 + index}`;
    const decisionDate = `2026-11-0${order}T16:00:00Z`;
    const dueDate = `2026-12-${12 + index * 5}T17:00:00Z`;

    await register('principles', 'statement', {
      statement: principle, rationale: problem, category: ['Product', 'Engineering', 'Business'][index],
      examples: delivery, status: 'Active', sortOrder: order
    });
    const objectiveId = await register('objectives', 'title', {
      title: outcome, description: `Aurora will measure ${metric} during the first customer pilot.`,
      timeframe: '2026 Q4', ownerId, status
    });
    const result = { description: `Improve ${metric}`, baseline, target, current, unit, linkedOutcome: outcome, ownerId, status };
    const rollup = existingOkrs.find(item => item.id === objectiveId);
    for (const keyResult of [
      result,
      { ...result, description: 'Complete pilot validation sessions', baseline: '0', target: '12', current: String(9 - index * 2), unit: 'sessions' }
    ]) {
      if (!rollup?.keyResults.some(item => item.description === keyResult.description)) {
        await api(`/okrs/objectives/${objectiveId}/key-results`, keyResult);
      }
    }

    const componentId = await register('components', 'name', {
      name, description: `${problem} The Aurora team will test the change with ${customer}.`, stack,
      modernizationStage: stage, status: ['In pilot', 'At risk', 'In build'][index], ownerId, backupOwnerId,
      repositoryUrl: `${url}/repos/${slug}`, workItemRef: workItem
    });
    const opportunityId = await register('opportunities', 'title', {
      title: `Validate ${name.toLowerCase()} with pilot customers`, problemStatement: problem,
      whyUsWhyNow: `The ${segment.toLowerCase()} pilot starts in December and has a named design partner.`,
      howWeWin: `Show a measurable improvement in ${metric} inside an existing customer workflow.`,
      whatHasToBeTrue: `${customer} supplies realistic pilot scenarios and agrees to the measurement plan.`,
      decision: index === 1 ? 'Assess' : 'Pursue', ownerId, objectiveId
    });
    await register('prototypes', 'name', {
      name: `${name} pilot prototype`, type: ['User', 'Feasibility', 'LiveData'][index],
      hypothesis: `The pilot can move ${metric} toward ${target} ${unit}.`,
      result: `Observed ${current} ${unit} in the scripted pilot.`, status: stage, opportunityId, ownerId
    });
    await register('reference-customers', 'name', {
      name: customer, segment, status: ['Testing', 'Engaged', 'Target'][index],
      notes: 'Fictional design partner for the Aurora pilot. Feedback reviewed every Thursday.', ownerId, productFocus: name
    });
    await register('backlog-items', 'title', {
      title: `Capture baseline evidence for ${name.toLowerCase()}`, description: problem,
      priority: ['P1', 'P0', 'P2'][index], status: ['Ready', 'In progress', 'Planned'][index],
      opportunityId, externalRef: workItem, ownerId
    });
    const roadmapItemId = await register('roadmap-items', 'title', {
      title: delivery, outcome, horizon, status: stage, objectiveId, componentId, ownerId, externalRef: workItem, sortOrder: order
    });
    await register('commitments', 'title', {
      title: `Complete release readiness for ${name.toLowerCase()}`, outcome,
      status: index === 2 ? 'Proposed' : 'Committed', targetDate: dueDate, roadmapItemId, ownerId, externalRef: workItem
    });
    const doDCriterionId = await register('dod-criteria', 'criterion', {
      criterion: `${name} acceptance checks pass`, category: ['Usability', 'Security', 'Data quality'][index],
      guidance: `Record the pilot baseline, current value, and a reproducible check for ${metric}.`, isMandatory: true, sortOrder: order
    });
    await register('source-of-truth', 'dataDomain', {
      dataDomain: system, authoritativeSystem: name, systemOfRecordComponentId: componentId, downstreamConsumers: 'Program dashboard and launch review',
      ownerId, notes: 'Snapshot at 09:00 UTC every Monday. Changes require the workstream owner’s approval.'
    });
    await register('stakeholders', 'name', {
      name: `${stream.owner} · ${name}`, type: ['Business', 'Security', 'Operations'][index], role: stream.role,
      interest: outcome, influence: ['High', 'High', 'Medium'][index], personId: ownerId, notes: 'Owns pilot acceptance and escalation to the steering group.'
    });
    await register('decisions', 'code', {
      code: `AUR-DEC-0${order}`, title: `Set the pilot boundary for ${name.toLowerCase()}`, type: 'Scope',
      context: problem, decisionMade: `Start with ${customer} and review outcomes before broader rollout.`,
      consequences: 'The release remains reversible until the pilot acceptance review.', status: 'Accepted', decidedById: sponsor.id, decidedOn: decisionDate
    });
    await register('adrs', 'code', {
      code: `AUR-ADR-0${order}`, title: `Isolate the ${name.toLowerCase()} pilot`, status: 'Accepted',
      context: `We need to deliver on ${stack} without interrupting existing customers.`,
      decisionMade: 'Enable the pilot via a cohort flag and record opt-in changes in the audit trail.',
      consequences: 'We can roll back a cohort independently and compare results with the baseline.', decidedOn: decisionDate, ownerId
    });
    await register('ownership', 'area', {
      area: `${name} rollout`, componentId, primaryOwnerId: ownerId, backupOwnerId,
      consulted: 'Aurora design partners and release engineering', informed: 'Program steering group', cadence: 'Every two weeks'
    });
    await register('doc-links', 'title', {
      title: `${name} pilot runbook`, kind: index === 0 ? 'User' : 'System',
      url: `${url}/docs/${slug}`, componentId, ownerId
    });
    await register('lessons', 'title', {
      title: `Capture the baseline early for ${name.toLowerCase()}`, context: 'Pilot dry run before cohort onboarding.',
      whatHappened: 'The first review lacked a comparable baseline for two scenarios.',
      action: 'Include the baseline capture in the release checklist.', status: index === 0 ? 'Closed' : 'Actioned', ownerId, doDCriterionId
    });
    const links = await api(`/links/${metadata.get('roadmap-items').entityType}/${roadmapItemId}`);
    if (!links.some(item => item.toId === objectiveId && item.type === 'Implements')) {
      await api('/links', {
        fromType: metadata.get('roadmap-items').entityType, fromId: roadmapItemId,
        toType: metadata.get('objectives').entityType, toId: objectiveId,
        type: 'Implements', note: 'This delivery item advances the linked Aurora objective.'
      });
    }
  }

  await register('components', 'name', {
    name: 'Pilot support handoff', description: '[confirm] the overnight escalation contact.',
    stack: 'Support workflow', modernizationStage: 'Planning', status: 'Needs ownership',
    ownerId: partner.id, repositoryUrl: `${url}/repos/support`, workItemRef: `${url}/delivery/AUR-104`
  });

  const uncovered = [];
  for (const [slug, descriptor] of metadata) {
    const items = populated.get(slug) ?? [];
    for (const { name } of descriptor.fields) {
      if (!fieldsOwnedByServer.has(name) && !items.some(item => item[camel(name)] != null && item[camel(name)] !== '')) {
        uncovered.push(`${slug}.${name}`);
      }
    }
  }
  if (uncovered.length) throw new Error(`Demo fields missing coverage: ${uncovered.join(', ')}`);

  const objectives = await api('/okrs');
  const gaps = await api('/gaps');
  console.log(JSON.stringify({
    workspace: workspace.name, workspaceId, registers: populated.size,
    registerRows: [...populated.values()].reduce((total, items) => total + items.length, 0),
    people: (await api('/people')).length,
    keyResults: objectives.reduce((total, objective) => total + objective.keyResults.length, 0),
    gaps: gaps.length, inserted
  }));
}

await seed();
