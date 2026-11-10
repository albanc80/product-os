namespace ProductOs.Domain.Common;

public enum PrincipleCategory { Engineering, Product, Business }
public enum PrincipleStatus { Active, Proposed, Retired }

public enum OkrStatus { NotStarted, OnTrack, AtRisk, Done, Planned, InProgress }

public enum OpportunityDecision { Assess, Pursue, Park, Kill }

public enum PrototypeType { Feasibility, User, LiveData }

public enum ReferenceCustomerStatus { Target, Engaged, Testing, Advocate }

public enum Horizon { Now, Next, Later }

public enum CommitmentStatus { Proposed, Committed, Delivered, Cancelled }

public enum DecisionType { Scope, Timeline, Quality, Cost, Vendor, Process }
public enum DecisionStatus { Proposed, Accepted, Superseded, Rejected }

public enum AdrStatus { Proposed, Accepted, Superseded }

public enum StakeholderType { Executive, Business, Operations, Customer, Vendor, Security, Governance }

public enum DocKind { System, User }

public enum LessonStatus { Open, Actioned, Closed, InProgress }

public enum PublishState { Draft, Published }

public enum ReviewStatus { Ok, Due, Overdue }

/// <summary>Typed cross-artifact relationship (§5.2).</summary>
public enum LinkType { RelatesTo, Implements, Supersedes, BlockedBy, DerivedFrom, EvidenceFor }
