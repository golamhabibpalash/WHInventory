// Fetches the current tenant's business type and unlocked capabilities once per page load and
// caches the result, so Vue pages can show or hide vertical-specific features (batch/expiry,
// prescriptions, drug fields) without each one re-querying the server.
const BusinessProfileManager = (() => {
    let _profile = null;
    let _inflight = null;

    const load = async () => {
        if (_profile) return _profile;
        if (_inflight) return _inflight;

        _inflight = AxiosManager.get('/BusinessProfile/GetBusinessProfile')
            .then((response) => {
                _profile = response?.data?.content ?? { businessType: 'GeneralRetail', capabilities: [] };
                _inflight = null;
                return _profile;
            })
            .catch(() => {
                // Fail closed: an unresolved profile grants no vertical capabilities.
                _profile = { businessType: 'GeneralRetail', capabilities: [] };
                _inflight = null;
                return _profile;
            });

        return _inflight;
    };

    const hasCapability = async (capability) => {
        const profile = await load();
        return (profile.capabilities ?? []).includes(capability);
    };

    const getBusinessType = async () => {
        const profile = await load();
        return profile.businessType;
    };

    return { load, hasCapability, getBusinessType };
})();
