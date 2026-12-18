const App = {
    setup() {
        const state = Vue.reactive({
            products: [],
            warehouses: [],
            customers: [],
            paymentMethods: [],
            prescriptions: [],
            search: '',
            cart: [],
            warehouseId: '',
            customerId: '',
            prescriptionId: '',
            paymentMethodId: '',
            amountPaid: 0,
            isSubmitting: false
        });

        const filteredProducts = Vue.computed(() => {
            const term = state.search.trim().toLowerCase();
            const list = state.products.filter(p => p.isActive !== false && p.physical !== false);
            if (!term) return list.slice(0, 60);
            return list.filter(p =>
                [p.name, p.number, p.barcode].some(v => (v ?? '').toLowerCase().includes(term))).slice(0, 60);
        });

        const cartTotal = Vue.computed(() =>
            state.cart.reduce((sum, l) => sum + (l.quantity || 0) * (l.unitPrice || 0), 0));

        const needsPrescription = Vue.computed(() =>
            state.cart.some(l => l.requiresPrescription));

        const services = {
            getProducts: async () => await AxiosManager.get('/Product/GetProductList', {}),
            getWarehouses: async () => await AxiosManager.get('/Warehouse/GetWarehouseList', {}),
            getCustomers: async () => await AxiosManager.get('/Customer/GetCustomerList', {}),
            getPaymentMethods: async () => await AxiosManager.get('/PaymentMethod/GetPaymentMethodList', {}),
            getPrescriptions: async () => await AxiosManager.get('/Prescription/GetPrescriptionList', {}),
            createSale: async (payload) => await AxiosManager.post('/Pos/CreatePosSale', payload),
        };

        const handler = {
            money: (v) => Number(v || 0).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 }),
            addToCart: (product) => {
                const existing = state.cart.find(l => l.productId === product.id);
                if (existing) {
                    existing.quantity += 1;
                } else {
                    state.cart.push({
                        productId: product.id,
                        name: product.name,
                        unitPrice: product.unitPrice || 0,
                        quantity: 1,
                        requiresPrescription: product.requiresPrescription === true
                    });
                }
            },
            removeLine: (idx) => state.cart.splice(idx, 1),
            clearCart: () => { state.cart = []; state.amountPaid = 0; state.prescriptionId = ''; },
            completeSale: async function () {
                if (state.cart.length === 0) return;
                if (!state.warehouseId) {
                    Swal.fire({ icon: 'warning', title: 'Select a warehouse', confirmButtonText: 'OK' });
                    return;
                }
                if (needsPrescription.value && !state.prescriptionId) {
                    Swal.fire({ icon: 'warning', title: 'Prescription required', text: 'One or more items require a linked prescription.', confirmButtonText: 'OK' });
                    return;
                }
                try {
                    state.isSubmitting = true;
                    const payload = {
                        warehouseId: state.warehouseId,
                        customerId: state.customerId || null,
                        prescriptionId: state.prescriptionId || null,
                        paymentMethodId: state.paymentMethodId || null,
                        amountPaid: state.amountPaid || 0,
                        lines: state.cart.map(l => ({ productId: l.productId, quantity: l.quantity, unitPrice: l.unitPrice })),
                        createdById: StorageManager.getUserId()
                    };
                    const response = await services.createSale(payload);
                    if (response.data.code === 200) {
                        const content = response.data.content ?? {};
                        handler.clearCart();
                        Swal.fire({ icon: 'success', title: 'Sale Completed', text: `${content.salesOrderNumber ?? ''} recorded.`, timer: 1500, showConfirmButton: false });
                    } else {
                        Swal.fire({ icon: 'error', title: 'Sale Failed', text: response.data.message ?? 'Please try again.', confirmButtonText: 'Try Again' });
                    }
                } catch (error) {
                    Swal.fire({ icon: 'error', title: 'Sale Failed', text: error.response?.data?.message ?? 'Please try again.', confirmButtonText: 'OK' });
                } finally {
                    state.isSubmitting = false;
                }
            }
        };

        Vue.onMounted(async () => {
            try {
                await SecurityManager.authorizePage(['Pos']);
                await SecurityManager.validateToken();

                const [prodResp, whResp, custResp, pmResp] = await Promise.all([
                    services.getProducts(), services.getWarehouses(), services.getCustomers(), services.getPaymentMethods()
                ]);
                state.products = prodResp?.data?.content?.data ?? [];
                state.warehouses = (whResp?.data?.content?.data ?? []).filter(w => w.systemWarehouse === false);
                state.customers = custResp?.data?.content?.data ?? [];
                state.paymentMethods = (pmResp?.data?.content?.data ?? []).filter(m => m.isActive !== false);
                if (state.warehouses.length) state.warehouseId = state.warehouses[0].id;

                // Prescriptions are only needed when the tenant runs the Rx workflow.
                if (await BusinessProfileManager.hasCapability('Prescriptions')) {
                    const rxResp = await services.getPrescriptions();
                    state.prescriptions = (rxResp?.data?.content?.data ?? []).filter(r => r.status === 0);
                }
            } catch (e) {
                console.error('POS failed to initialise', e);
            }
        });

        return { state, handler, filteredProducts, cartTotal, needsPrescription };
    }
};

Vue.createApp(App).mount('#app');
